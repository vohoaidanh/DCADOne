// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T3: invalid files produce specific errors naming the file, the JSON path and the line.</summary>
public sealed class ReaderTests
{
    private const string Id1 = "00000000-0000-7000-8000-000000000001";

    private static readonly InvalidOperationException Inner = new("inner");

    [Fact]
    public void MissingProjectFile_IsReported()
    {
        var files = ProjectFormat.Serialize(Files.Minimal()).Where(f => f.Key != ProjectLayout.ProjectFile).ToDictionary();

        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(files));

        Assert.Equal(ProjectLayout.ProjectFile, error.File);
    }

    [Fact]
    public void SyntaxError_HasFileAndLine()
    {
        var error = Fails(ProjectLayout.WiresFile, "{\n  \"formatVersion\": 1,\n  \"wires\": [,]\n}\n");

        Assert.Equal(ProjectLayout.WiresFile, error.File);
        Assert.Equal(3, error.LineNumber);
    }

    [Theory]
    [InlineData("{\"formatVersion\":1,\"devices\":[],\"colour\":1}", "colour")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":\"K1\"}]}", "part")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"x\",\"tag\":\"K1\",\"part\":\"a/b\"}]}", "$.devices[0].id")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":null,\"part\":\"a/b\"}]}", "$.devices[0].tag")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":\"K1\",\"part\":\"A B\"}]}", "not a valid part id")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":\"K1\",\"part\":\"Bosch/X\"}]}", "not a valid part id")]
    [InlineData("{\"formatVersion\":1,\"devices\":[],\"devices\":[]}", "devices")]
    [InlineData("{\"formatVersion\":1,\"devices\":[]} // comment", "")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":\"K1\",\"part\":\"a/b\",\"ioAssignments\":[{\"port\":\"X\",\"pin\":\"1\",\"kind\":\"warpDrive\"}]}]}", "$.devices[0].ioAssignments[0].kind")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":\"K1\",\"part\":\"a/b\",\"dynamicPins\":2.5}]}", "dynamicPins")]
    [InlineData("{\"formatVersion\":1,\"devices\":[{\"id\":\"" + Id1 + "\",\"tag\":\"K1\",\"part\":\"a/b\",\"dynamicPins\":\"2\"}]}", "dynamicPins")]
    public void InvalidDevicesFile_NamesThePlace(string json, string expected)
    {
        var error = Fails(ProjectLayout.DevicesFile, json);

        Assert.Equal(ProjectLayout.DevicesFile, error.File);
        Assert.Contains(expected, (error.JsonPath ?? string.Empty) + " " + error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateIdsInOneFile_AreReported()
    {
        const string device = "{\"id\":\"" + Id1 + "\",\"tag\":\"K1\",\"part\":\"a/b\"}";

        var error = Fails(ProjectLayout.DevicesFile, $"{{\"formatVersion\":1,\"devices\":[{device},{device}]}}");

        Assert.Contains("Duplicate device id", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateIdsAcrossFiles_NameBothFiles()
    {
        const string sheet = "{\"formatVersion\":1,\"id\":\"" + Id1 + "\",\"number\":1,\"template\":\"A3-landscape\"}";
        var files = Files.Minimal().With("sheets/a.json", sheet);
        files["sheets/b.json"] = Encoding.UTF8.GetBytes(sheet);

        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(files));

        Assert.Equal("sheets/b.json", error.File);
        Assert.Contains("sheets/a.json", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"symbols\":[{\"id\":\"00000000-0000-7000-8000-000000000002\",\"device\":\"00000000-0000-7000-8000-000000000003\",\"position\":{\"x\":0,\"y\":0},\"rotation\":45}]", "Rotation must be")]
    [InlineData("\"wireGraphics\":[{\"id\":\"00000000-0000-7000-8000-000000000002\",\"wire\":\"00000000-0000-7000-8000-000000000003\",\"start\":{\"kind\":\"teleport\"},\"end\":{\"kind\":\"teleport\"}}]", "teleport")]
    [InlineData("\"texts\":[{\"id\":\"00000000-0000-7000-8000-000000000002\",\"text\":\"x\",\"position\":{\"x\":1e999,\"y\":0}}]", "$.texts[0].position.x")]
    public void InvalidSheetFile_IsReported(string body, string expected)
    {
        var error = Fails("sheets/s.json", "{\"formatVersion\":1,\"id\":\"" + Id1 + "\",\"number\":1,\"template\":\"t\"," + body + "}");

        Assert.Equal("sheets/s.json", error.File);
        Assert.Contains(expected, (error.JsonPath ?? string.Empty) + " " + error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidColor_IsReported()
    {
        var error = Fails(ProjectLayout.ProjectFile, "{\"formatVersion\":1,\"meta\":{\"name\":\"x\",\"createdAt\":\"2026-10-18T00:00:00Z\"},\"colorTable\":[{\"code\":\"RD\",\"rgb\":\"red\"}]}");

        Assert.Contains("#RRGGBB", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANullDefaultSymbolList_IsReadAsEmpty()
    {
        const string json = "{\"formatVersion\":1,\"meta\":{\"name\":\"x\",\"createdAt\":\"2026-10-18T00:00:00Z\"},\"settings\":{\"drawing\":{\"defaultSymbols\":{\"relay\":null}}}}";

        var document = ProjectFormat.Deserialize(Files.Minimal().With(ProjectLayout.ProjectFile, json)).Document;

        Assert.Empty(document.Settings.Drawing.DefaultSymbols[PartCategory.Relay]);
    }

    [Fact]
    public void ATagFormatAlone_KeepsTheStandardDefaultSymbols()
    {
        const string json = "{\"formatVersion\":1,\"meta\":{\"name\":\"x\",\"createdAt\":\"2026-10-18T00:00:00Z\"},\"settings\":{\"drawing\":{\"tagFormat\":\"-{tag}\"}}}";

        var document = ProjectFormat.Deserialize(Files.Minimal().With(ProjectLayout.ProjectFile, json)).Document;

        Assert.Equal(DrawingSettings.DashTag, document.Settings.Drawing.TagFormat);
        Assert.Equal(DrawingSettings.StandardDefaultSymbols, document.Settings.Drawing.DefaultSymbols);
    }

    [Fact]
    public void NoDefaultSymbols_StayNone_ThroughARoundTrip()
    {
        const string json = "{\"formatVersion\":1,\"meta\":{\"name\":\"x\",\"createdAt\":\"2026-10-18T00:00:00Z\"},\"settings\":{\"drawing\":{\"defaultSymbols\":{}}}}";

        var document = ProjectFormat.Deserialize(Files.Minimal().With(ProjectLayout.ProjectFile, json)).Document;
        var again = ProjectFormat.Deserialize(ProjectFormat.Serialize(document)).Document;

        Assert.Empty(document.Settings.Drawing.DefaultSymbols);
        Assert.Empty(again.Settings.Drawing.DefaultSymbols);
    }

    [Fact]
    public void AnchorDiscriminator_MayComeAfterOtherProperties()
    {
        const string json = "{\"formatVersion\":1,\"id\":\"" + Id1 + "\",\"number\":1,\"template\":\"t\",\"wireGraphics\":[{\"id\":\"00000000-0000-7000-8000-000000000002\",\"wire\":\"00000000-0000-7000-8000-000000000003\",\"start\":{\"position\":{\"x\":1,\"y\":2},\"direction\":\"left\",\"kind\":\"offSheet\"},\"end\":{\"symbol\":\"00000000-0000-7000-8000-000000000004\",\"port\":\"P\",\"pin\":\"1\",\"kind\":\"pin\"}}]}";

        var sheet = ProjectFormat.Deserialize(Files.Minimal().With("sheets/s.json", json)).Document.Sheets.Values.Single();

        Assert.Single(sheet.WireGraphics);
    }

    [Fact]
    public void Bom_IsTolerated()
    {
        var files = ProjectFormat.Serialize(Files.Minimal()).ToDictionary();
        files[ProjectLayout.DevicesFile] = [0xEF, 0xBB, 0xBF, .. files[ProjectLayout.DevicesFile]];

        Assert.Empty(ProjectFormat.Deserialize(files).Document.Devices);
    }

    [Fact]
    public void OptionalFiles_MayBeMissing_AndUnknownFilesAreReported()
    {
        var files = new Dictionary<string, byte[]>
        {
            [ProjectLayout.ProjectFile] = ProjectFormat.Serialize(Files.Minimal())[ProjectLayout.ProjectFile],
            ["notes.txt"] = "hello"u8.ToArray(),
        };

        var result = ProjectFormat.Deserialize(files);

        Assert.Equal(Files.Minimal(), result.Document);
        Assert.Contains(result.Issues, i => i.Code == "FILE_IGNORED" && i.Subject == "notes.txt");
    }

    [Fact]
    public void TooLargeFile_IsRefused()
    {
        var files = ProjectFormat.Serialize(Files.Minimal()).ToDictionary();
        files[ProjectLayout.WiresFile] = new byte[ProjectFormat.MaxFileBytes + 1];

        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(files));

        Assert.Contains("larger than", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LiteralNull_IsRefused()
    {
        var error = Fails(ProjectLayout.WiresFile, "null");

        Assert.Equal(ProjectLayout.WiresFile, error.File);
    }

    [Fact]
    public void InvariantViolations_AreReportedAsIssues_NotErrors()
    {
        const string wire = "{\"formatVersion\":1,\"wires\":[{\"id\":\"" + Id1 + "\",\"number\":\"1\",\"a\":{\"device\":\"00000000-0000-7000-8000-000000000009\",\"port\":\"P\",\"pin\":\"1\"},\"b\":{\"device\":\"00000000-0000-7000-8000-000000000009\",\"port\":\"P\",\"pin\":\"2\"},\"csaMm2\":0.5,\"color\":\"RD\"}]}";

        var result = ProjectFormat.Deserialize(Files.Minimal().With(ProjectLayout.WiresFile, wire));

        Assert.Single(result.Document.Wires);
        Assert.Contains(result.Issues, i => i.Severity == ProjectIssueSeverity.Error && i.Subject!.StartsWith("wire:", StringComparison.Ordinal));
    }

    [Fact]
    public void Exceptions_HaveStandardConstructors()
    {
        Assert.Equal("m", new ProjectFormatException("m").Message);
        Assert.NotNull(new ProjectFormatException().Message);
        Assert.Same(Inner, new ProjectFormatException("m", Inner).InnerException);
        Assert.Equal("m", new ProjectVersionException("m").Message);
        Assert.NotNull(new ProjectVersionException().Message);
        Assert.Same(Inner, new ProjectVersionException("m", Inner).InnerException);
        Assert.Null(new ProjectFormatException("m").File);
        Assert.Contains("FILE_IGNORED", new ProjectIssue(ProjectIssueSeverity.Warning, "FILE_IGNORED", "x").ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Serialize_RefusesUnrepresentableDocuments()
    {
        var doc = Files.Minimal();
        var topology = new Topology { Id = new TopologyId(Guid.NewGuid()) };
        var harness = new Harness { Id = new HarnessId(Guid.Empty), Tag = "W", TopologyId = topology.Id };

        Assert.Throws<InvalidOperationException>(() => ProjectFormat.Serialize(doc with { Topologies = doc.Topologies.Add(topology.Id, topology) }));
        Assert.Throws<InvalidOperationException>(() => ProjectFormat.Serialize(doc with { Harnesses = doc.Harnesses.Add(harness.Id, harness) }));
        Assert.Throws<InvalidOperationException>(() => ProjectFormat.Serialize(doc with { ExtFiles = doc.ExtFiles.Add("../x.json", "{}") }));
    }

    private static ProjectFormatException Fails(string path, string json) =>
        Assert.ThrowsAny<ProjectFormatException>(() => ProjectFormat.Deserialize(Files.Minimal().With(path, json)));
}
