// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>P11 (ADR 0023): the parts shipped in <c>library/</c>, read on their own - the test parts are not loaded.</summary>
public sealed class BundledPartsTests
{
    private static readonly LibraryStore Library = LibraryStore.Load([Repo.Library]);

    private static readonly string Readme = File.ReadAllText(Path.Combine(Repo.Library, "README.md"));

    public static TheoryData<string> PartIds => new(Library.Parts.Select(p => p.Id.Value));

    [Fact]
    public void TheLibrary_LoadsWithoutIssues() => Assert.Empty(Library.Issues);

    [Theory]
    [MemberData(nameof(PartIds))]
    public void EveryPart_IsValid_AndInAGroupOfTheLibrary(string id)
    {
        var part = Part(id);
        var report = PartValidator.Validate(part);

        Assert.Empty(report.Errors);
        Assert.Equal(report.Completeness, part.Completeness);
        if (id.StartsWith("generic/", StringComparison.Ordinal))
        {
            Assert.Equal("Generic", part.Manufacturer);
            Assert.Equal(Completeness.Complete, report.Completeness);
        }
        else
        {
            // A maker's part: what it was checked against is in the library's README. Partial = the plug that mates it is not in the library.
            Assert.NotEqual("Generic", part.Manufacturer);
            Assert.Contains($"`{id}`", Readme, StringComparison.Ordinal);
            Assert.All(report.Missing, m => Assert.StartsWith("mating part for port", m, StringComparison.Ordinal));
        }

        Assert.False(string.IsNullOrWhiteSpace(part.Description));
        Assert.Contains(Library.ProductGroups, g => g.Id == part.Group);
        Assert.Equal("CC-BY-SA-4.0", part.Provenance?.License);
    }

    [Theory]
    [MemberData(nameof(PartIds))]
    public void EveryDevicePart_HasFunctionsOfItsOwn_ThatASymbolDraws(string id)
    {
        var part = Part(id);
        if (!PartKinds.IsDevice(part))
        {
            return;
        }

        Assert.NotEmpty(part.Functions);
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);
        Assert.Equal(part.Functions.Select(f => f.Id), SymbolResolver.Roles(document, Library, part));
        Assert.All(part.Functions, f => Assert.NotNull(SymbolResolver.Find(document, Library, part, f.Id)));
    }

    [Theory]
    [InlineData("electrical/protection/fuse-ato", "dcad/fuse", "1 2 3 5 7.5 10 15 20 25 30 40")]
    [InlineData("electrical/protection/fuse-mini", "dcad/fuse", "2 3 4 5 7.5 10 15 20 25 30")]
    [InlineData("electrical/protection/fuse-micro", "dcad/fuse", "5 7.5 10 15 20 25 30")]
    [InlineData("electrical/protection/fuse-maxi", "dcad/fuse", "20 25 30 35 40 50 60 70 80")]
    [InlineData("electrical/protection/fuse-bolt", "dcad/fuse", "30 40 50 60 70 80 100 125 60 80 100 125 150 175 200 225 250")]
    [InlineData("electrical/protection/breaker", "dcad/circuit-breaker", "5 7.5 10 15 20 25 30")]
    public void AProtectionSeries_HasItsRatings_AndEachPinCarriesThem(string group, string block, string ratings)
    {
        var parts = Library.Parts.Where(p => p.Group == ProductGroupId.Parse(group)).ToList();

        Assert.Equal(ratings.Split(' ').Order(), parts.Select(p => Assert.Single(p.Functions).Values["rating"]).Order());
        Assert.All(parts, p =>
        {
            var function = Assert.Single(p.Functions);
            var rating = function.Values["rating"];
            Assert.Equal(FunctionTypeId.Parse(block), function.Type);
            Assert.Contains($" {rating} A,", p.Description);
            Assert.EndsWith($"-{rating}a", p.Id.Value);
            var pins = Assert.Single(p.ConnectionPoints).Pins;
            Assert.Equal(2, pins.Count);
            Assert.All(pins, pin => Assert.Equal(double.Parse(rating, CultureInfo.InvariantCulture), pin.MaxCurrentA));
        });
    }

    /// <summary>A controller's or a smart sensor's channels can be read: each has its supply, and its bus pins say high and low.</summary>
    [Theory]
    [InlineData("danfoss/mc024-01a", 14 + 4, 1)]
    [InlineData("ifm/cr710s", 20 + 1 + 16, 4)]
    [InlineData("ifm/cr711s", 32 + 2 + 27, 4)]
    [InlineData("danfoss/cs500", 6, 2)]
    [InlineData("novatel/smart7", 0, 1)]
    [InlineData("danfoss/js1000-can", 0, 1)]
    [InlineData("megatron/try54", 0, 1)]
    [InlineData("danfoss/11101205", 0, 1)]
    public void ASmartDevice_HasItsChannels(string id, int inputsAndOutputs, int buses)
    {
        var functions = Part(id).Functions;
        string[] other = ["dcad/io-power", "dcad/io-ground", "dcad/io-supply", "dcad/io-can"];

        Assert.Contains(functions, f => f.Type.ToString() == "dcad/io-power");
        Assert.Equal(inputsAndOutputs, functions.Count(f => !other.Contains(f.Type.ToString())));
        var can = functions.Where(f => f.Type.ToString() == "dcad/io-can").ToList();
        Assert.Equal(buses, can.Count);
        Assert.All(can, f => Assert.Equal((PinRole.CanH, PinRole.CanL), (RoleOf(id, f.Points["H"]), RoleOf(id, f.Points["L"]))));
    }

    /// <summary>The plug named for a connector has as many cavities as the connector has pins.</summary>
    [Fact]
    public void AMatingPlug_FitsItsConnector()
    {
        var mated = Library.Parts.SelectMany(p => p.ConnectionPoints.SelectMany(c => c.MatingPartIds.Select(m => (Part: p.Id, Pins: c.Pins.Count, Mate: m)))).ToList();

        Assert.NotEmpty(mated);
        Assert.All(mated, m => Assert.Equal(m.Pins, Part(m.Mate.Value).Housing!.Cavities.Count));
        Assert.All(Library.Parts.Where(p => p.Housing is not null).SelectMany(p => p.Housing!.Cavities).SelectMany(c => c.CompatibleTerminalIds), t => Assert.NotNull(Part(t.Value).Terminal));
    }

    private static PinRole RoleOf(string id, LocalPinRef at) => Part(id).ConnectionPoints.Single(c => c.Id == at.Port).Pins.Single(p => p.Id == at.Pin).Role;

    [Fact]
    public void PartFiles_AreInCanonicalForm()
    {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Repo.Library, "parts"), "*.json", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            var canonical = PartFile.Write(PartFile.Read(bytes, file));
            if (Repo.UpdateGolden)
            {
                File.WriteAllBytes(file, canonical);
                bytes = canonical;
            }

            Assert.True(bytes.AsSpan().SequenceEqual(canonical), $"{file} is not canonical; rerun with DCAD_UPDATE_GOLDEN=1.");
        }
    }

    private static Part Part(string id) => Library.TryGetPart(PartId.Parse(id), out var part) ? part : throw new InvalidOperationException(id);
}
