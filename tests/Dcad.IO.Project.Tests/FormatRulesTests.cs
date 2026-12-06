// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>docs/05-file-format.md section 2: the exact textual form of the files.</summary>
public sealed class FormatRulesTests
{
    [Fact]
    public void Files_AreUtf8WithoutBom_LfOnly_EvenIndent_TrailingNewline()
    {
        var files = ProjectFormat.Serialize(RandomDocuments.Create(3));

        Assert.All(files, f =>
        {
            Assert.False(f.Value.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]), f.Key);
            var text = Encoding.UTF8.GetString(f.Value);
            Assert.DoesNotContain('\r', text);
            Assert.EndsWith("\n", text, StringComparison.Ordinal);
            Assert.False(text.EndsWith("\n\n", StringComparison.Ordinal), f.Key);
            Assert.All(text.Split('\n').Where(l => l.Length > 0), l => Assert.Equal(0, (l.Length - l.TrimStart(' ').Length) % 2));
        });
    }

    [Fact]
    public void ProjectFile_OfANewProject_MatchesTheDocumentedShape()
    {
        var text = ProjectFormat.Serialize(Files.Minimal()).Text(ProjectLayout.ProjectFile);

        Assert.StartsWith(
            "{\n  \"formatVersion\": 1,\n  \"meta\": {\n    \"name\": \"Demo\",\n    \"createdAt\": \"2026-10-18T00:00:00Z\"\n  },\n  \"locations\": [",
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain("\"settings\"", text, StringComparison.Ordinal);
        Assert.Contains("\"rgb\": \"#E00000\"", text, StringComparison.Ordinal);
        Assert.Contains("\"vi\": \"Đỏ\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryVersionedFile_StartsWithTheFormatVersion()
    {
        var files = ProjectFormat.Serialize(RandomDocuments.Create(11));

        Assert.All(files.Where(f => !f.Key.StartsWith("ext/", StringComparison.Ordinal)), f =>
            Assert.StartsWith("{\n  \"formatVersion\": 1,\n", Encoding.UTF8.GetString(f.Value), StringComparison.Ordinal));
    }

    [Fact]
    public void Numbers_AreRoundedTo4Decimals_AndDefaultsOmitted()
    {
        var doc = Files.Minimal() with
        {
            Settings = new ProjectSettings { BundleFactor = 1.123456789, DefaultWireEndAllowanceMm = 30.00001 },
        };

        var text = ProjectFormat.Serialize(doc).Text(ProjectLayout.ProjectFile);

        Assert.Contains("\"bundleFactor\": 1.1235", text, StringComparison.Ordinal);
        Assert.DoesNotContain("defaultWireEndAllowanceMm", text, StringComparison.Ordinal);
        Assert.Equal(text, ProjectFormat.Serialize(ProjectFormat.Deserialize(ProjectFormat.Serialize(doc)).Document).Text(ProjectLayout.ProjectFile));
    }

    [Fact]
    public void NonFiniteNumbers_CannotBeWritten()
    {
        var doc = Files.Minimal() with { Settings = new ProjectSettings { BundleFactor = double.NaN } };

        Assert.ThrowsAny<Exception>(() => ProjectFormat.Serialize(doc));
    }

    [Fact]
    public void Devices_AreSortedByTag()
    {
        var doc = Files.Minimal();
        foreach (var (n, tag) in new[] { (1, "K10"), (2, "A1"), (3, "K2") })
        {
            var device = new Device { Id = new DeviceId(Guid.Parse($"00000000-0000-7000-8000-00000000000{n}")), Tag = tag, Parts = DeviceParts.Only(BuiltInParts.Splice) };
            doc = new AddDevice(device).Apply(doc, CommandContext.Default).Document!;
        }

        var text = ProjectFormat.Serialize(doc).Text(ProjectLayout.DevicesFile);

        Assert.True(text.IndexOf("\"A1\"", StringComparison.Ordinal) < text.IndexOf("\"K10\"", StringComparison.Ordinal));
        Assert.True(text.IndexOf("\"K10\"", StringComparison.Ordinal) < text.IndexOf("\"K2\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Enums_AreCamelCaseStrings()
    {
        var all = string.Concat(ProjectFormat.Serialize(RandomDocuments.Create(5)).Values.Select(Encoding.UTF8.GetString));

        Assert.DoesNotMatch("\"(kind|category|function|direction|completeness)\": [0-9]", all);
        Assert.DoesNotMatch("\"(kind|category|function|direction|completeness)\": \"[A-Z]", all);
        Assert.DoesNotMatch("\"rotation\": \"", all);
    }

    [Fact]
    public void PartFiles_UsePortableNames()
    {
        Assert.Equal("parts/~nul~/~con.x~.json", ProjectLayout.PartPath(PartId.Parse("nul/con.x")));
        Assert.Equal("parts/bosch/0332019150.json", ProjectLayout.PartPath(PartId.Parse("bosch/0332019150")));
    }

    [Theory]
    [InlineData("project.json", ProjectFileKind.Project)]
    [InlineData("devices.json", ProjectFileKind.Devices)]
    [InlineData("wires.json", ProjectFileKind.Wires)]
    [InlineData("cables.json", ProjectFileKind.Cables)]
    [InlineData("networks.json", ProjectFileKind.Networks)]
    [InlineData("sheets/abc.json", ProjectFileKind.Sheet)]
    [InlineData("harnesses/abc.json", ProjectFileKind.Harness)]
    [InlineData("parts/a/b.json", ProjectFileKind.Part)]
    [InlineData("symbols/dcad.iec/relay-coil.json", ProjectFileKind.Symbol)]
    [InlineData("symbols/x.json", ProjectFileKind.None)]
    [InlineData("ext/acme.panel/rails.json", ProjectFileKind.Extension)]
    [InlineData("ext/acme/sub/x.json", ProjectFileKind.Extension)]
    [InlineData("ext/Acme/x.json", ProjectFileKind.None)]
    [InlineData("parts/a/b/c.json", ProjectFileKind.None)]
    [InlineData("sheets/x.json.tmp", ProjectFileKind.None)]
    [InlineData("sheets/.x.json", ProjectFileKind.None)]
    [InlineData("sheets/sub/x.json", ProjectFileKind.None)]
    [InlineData("README.md", ProjectFileKind.None)]
    [InlineData(".backup/x/project.json", ProjectFileKind.None)]
    public void Classify_KnowsEveryFileDcadOwns(string path, ProjectFileKind kind) => Assert.Equal(kind, ProjectLayout.Classify(path));
}
