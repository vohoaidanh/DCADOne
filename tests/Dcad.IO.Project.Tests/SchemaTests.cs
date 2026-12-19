// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;
using NJsonSchema;

namespace Dcad.IO.Project.Tests;

/// <summary>
/// M2-T3: the published JSON Schemas (schemas/v1) agree with what dcad writes and reject malformed files.
/// Schema validation is test-only (open-questions D2); the runtime reader validates strictly by itself.
/// </summary>
public sealed class SchemaTests
{
    public static TheoryData<int> Seeds => new(Enumerable.Range(1, 15));

    public static TheoryData<string, string> InvalidFiles => new()
    {
        { "devices.json", "{\"formatVersion\":1,\"devices\":[],\"colour\":1}" },
        { "devices.json", "{\"formatVersion\":1,\"devices\":[{\"id\":\"00000000-0000-7000-8000-000000000001\",\"parts\":[{\"part\":\"a/b\"}]}]}" },
        { "devices.json", "{\"formatVersion\":1,\"devices\":[{\"id\":\"nope\",\"tag\":\"K1\",\"parts\":[{\"part\":\"a/b\"}]}]}" },
        { "devices.json", "{\"formatVersion\":1,\"devices\":[{\"id\":\"00000000-0000-7000-8000-000000000001\",\"tag\":\"K1\",\"parts\":[{\"part\":\"Bosch\"}]}]}" },
        { "devices.json", "{\"formatVersion\":2,\"devices\":[]}" },
        { "wires.json", "{\"formatVersion\":1,\"wires\":[{\"id\":\"00000000-0000-7000-8000-000000000001\",\"number\":\"1\",\"a\":{},\"b\":{},\"csaMm2\":0.5,\"color\":\"RD\"}]}" },
        { "networks.json", "{\"formatVersion\":1,\"networks\":[{\"id\":\"00000000-0000-7000-8000-000000000001\",\"name\":\"CAN\",\"kind\":\"flexray\"}]}" },
        { "sheets/s.json", "{\"formatVersion\":1,\"id\":\"00000000-0000-7000-8000-000000000001\",\"number\":1,\"template\":\"t\",\"symbols\":[{\"id\":\"00000000-0000-7000-8000-000000000002\",\"device\":\"00000000-0000-7000-8000-000000000003\",\"position\":{\"x\":0,\"y\":0},\"rotation\":45}]}" },
        { "project.json", "{\"formatVersion\":1,\"meta\":{\"name\":\"x\",\"createdAt\":\"2026-10-18T00:00:00Z\"},\"colorTable\":[{\"code\":\"RD\",\"rgb\":\"red\"}]}" },
        { "parts/a/b.json", "{\"formatVersion\":1,\"id\":\"a/b\",\"manufacturer\":\"A\",\"mpn\":\"b\",\"group\":\"electrical/relays\",\"completeness\":\"complete\",\"revision\":1,\"connectionPoints\":[{\"id\":\"P\",\"kind\":\"blade\",\"pins\":[{\"id\":\"1\",\"role\":\"magic\"}]}]}" },
        { "parts/a/b.json", "{\"formatVersion\":1,\"id\":\"a/b\",\"manufacturer\":\"A\",\"mpn\":\"b\",\"group\":\"electrical/Relays\",\"completeness\":\"complete\",\"revision\":1}" },
        { "parts/a/b.json", "{\"formatVersion\":1,\"id\":\"a/b\",\"manufacturer\":\"A\",\"mpn\":\"b\",\"group\":\"Dcad/din\",\"completeness\":\"complete\",\"revision\":1}" },
        { "parts/a/b.json", "{\"formatVersion\":1,\"id\":\"a/b\",\"manufacturer\":\"A\",\"mpn\":\"b\",\"group\":\"\",\"completeness\":\"complete\",\"revision\":1}" },
    };

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task RandomDocumentFiles_MatchTheSchemas(int seed)
    {
        foreach (var (path, bytes) in ProjectFormat.Serialize(RandomDocuments.Create(seed)))
        {
            await AssertValid(path, bytes);
        }
    }

    [Fact]
    public async Task SampleProjectFiles_MatchTheSchemas()
    {
        foreach (var (path, bytes) in Repo.ReadCommittedTree(Repo.HeadlampSample))
        {
            await AssertValid(path, bytes);
        }
    }

    [Fact]
    public async Task BundledLibraryFiles_MatchTheSchemas()
    {
        var library = await JsonSchema.FromFileAsync(Path.Combine(Repo.Schemas, "library.schema.json"), TestContext.Current.CancellationToken);
        Assert.Empty(library.Validate(await File.ReadAllTextAsync(Path.Combine(Repo.Library, ProjectLayout.LibraryManifestFile), TestContext.Current.CancellationToken)));
        foreach (var part in LibraryStore.Load([Repo.Library]).Parts)
        {
            await AssertValid(ProjectLayout.PartPath(part.Id), PartFile.Write(part with { SourceLibrary = null }));
        }

        foreach (var symbol in LibraryStore.Load([Repo.Library]).Symbols)
        {
            await AssertValid(ProjectLayout.SymbolPath(symbol.Id), SymbolFile.Write(symbol with { SourceLibrary = null }));
        }

        foreach (var template in LibraryStore.Load([Repo.Library]).PlotFrames)
        {
            await AssertValid(ProjectLayout.PlotFramePath(template.Id), PlotFrameFile.Write(template));
        }

        foreach (var block in LibraryStore.Load([Repo.Library]).TitleBlocks)
        {
            await AssertValid(ProjectLayout.TitleBlockPath(block.Id), TitleBlockFile.Write(block));
        }
    }

    [Theory]
    [MemberData(nameof(InvalidFiles))]
    public async Task MalformedFiles_AreRejectedByTheSchemaAndTheReader(string path, string json)
    {
        var schema = await SchemaFor(path);

        Assert.NotEmpty(schema.Validate(json));
        Assert.ThrowsAny<ProjectFormatException>(() => ProjectFormat.Deserialize(Files.Minimal().With(path, json)));
    }

    private static async Task AssertValid(string path, byte[] bytes)
    {
        if (ProjectLayout.Classify(path) == ProjectFileKind.Extension)
        {
            return;
        }

        var errors = (await SchemaFor(path)).Validate(Encoding.UTF8.GetString(bytes));

        Assert.True(errors.Count == 0, $"{path}: {string.Join("; ", errors.Select(e => $"{e.Path} {e.Kind}"))}");
    }

    private static Task<JsonSchema> SchemaFor(string path)
    {
        var name = ProjectLayout.Classify(path) switch
        {
            ProjectFileKind.Project => "project",
            ProjectFileKind.Devices => "devices",
            ProjectFileKind.Wires => "wires",
            ProjectFileKind.Cables => "cables",
            ProjectFileKind.Networks => "networks",
            ProjectFileKind.Sheet => "sheet",
            ProjectFileKind.Harness => "harness",
            ProjectFileKind.Part => "part",
            ProjectFileKind.Symbol => "symbol",
            ProjectFileKind.PlotFrame => "plotframe",
            ProjectFileKind.TitleBlock => "titleblock",
            ProjectFileKind.FunctionTypes => "functions",
            ProjectFileKind.ProductGroups => "product-groups",
            var kind => throw new ArgumentOutOfRangeException(nameof(path), kind, path),
        };
        return JsonSchema.FromFileAsync(Path.Combine(Repo.Schemas, name + ".schema.json"), TestContext.Current.CancellationToken);
    }

    /// <summary>Every kind of page is written, read back, and allowed by the schema (a formboard's harness is the validator's business).</summary>
    [Fact]
    public async Task EveryKindOfPage_IsWritten_ReadBack_AndMatchesTheSchema()
    {
        var kinds = Enum.GetValues<SheetKind>().Where(k => k != SheetKind.Formboard).ToList();
        var sheets = kinds.Select((kind, i) => new Sheet { Id = SheetId.New(), Number = i + 1, Kind = kind, PlotFrameId = PlotFrameDefaults.A3LandscapeId });
        var files = ProjectFormat.Serialize(ProjectDocument.Create("Pages", DateTimeOffset.UnixEpoch) with { Sheets = Dcad.Core.Collections.ValueDictionary.FromValues(sheets, s => s.Id) });

        foreach (var (path, bytes) in files)
        {
            await AssertValid(path, bytes);
        }

        Assert.Equal(kinds, ProjectFormat.Deserialize(files).Document.Sheets.Values.OrderBy(s => s.Number).Select(s => s.Kind));
    }
}
