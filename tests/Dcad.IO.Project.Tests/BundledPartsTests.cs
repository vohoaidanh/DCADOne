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

    public static TheoryData<string> PartIds => new(Library.Parts.Select(p => p.Id.Value));

    [Fact]
    public void TheLibrary_LoadsWithoutIssues() => Assert.Empty(Library.Issues);

    [Theory]
    [MemberData(nameof(PartIds))]
    public void EveryPart_IsGeneric_Complete_AndInAGroupOfTheLibrary(string id)
    {
        var part = Part(id);
        var report = PartValidator.Validate(part);

        Assert.Empty(report.Errors);
        Assert.Equal(Completeness.Complete, report.Completeness);
        Assert.Equal(report.Completeness, part.Completeness);
        Assert.Equal("Generic", part.Manufacturer);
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
