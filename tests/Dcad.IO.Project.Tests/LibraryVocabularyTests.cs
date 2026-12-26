// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Text.Json;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.IO.Project.Library;
using NJsonSchema;

namespace Dcad.IO.Project.Tests;

/// <summary>ADR 0023 step P2: a library's function types (<c>functions/*.json</c>) and product groups (<c>product-groups.json</c>).</summary>
public sealed class LibraryVocabularyTests
{
    private static string FunctionsFile => Path.Combine(Repo.Library, ProjectLayout.FunctionsFolder, "dcad.json");

    private static string SymbolGroupsPath => Path.Combine(Repo.Library, ProjectLayout.SymbolGroupsFile);

    private static string GroupsFile => Path.Combine(Repo.Library, ProjectLayout.ProductGroupsFile);

    [Fact]
    public void TheBundledLibrary_HasItsFunctionTypesAndGroups_AndEverySymbolDrawsOne()
    {
        var store = LibraryStore.Load([Repo.Library]);

        Assert.Empty(store.Issues);
        Assert.True(store.FunctionTypes.Count >= 50);
        Assert.Contains(store.FunctionTypes, t => t.Id == FunctionTypeId.Parse("dcad/coil") && t.Main);
        Assert.Equal(PartKind.Device, ProductGroups.KindOf(store, ProductGroupId.Parse("electrical/relays/mini")));
        Assert.Equal("K", ProductGroups.TagPrefixOf(store, ProductGroupId.Parse("electrical/relays/mini")));
        Assert.Equal("Q", ProductGroups.TagPrefixOf(store, ProductGroupId.Parse("electrical/relays/contactor")));
        Assert.Equal(PartKind.Housing, ProductGroups.KindOf(store, ProductGroupId.ConnectorHousing));
        Assert.All(ProductGroupId.BuiltIn, g => Assert.NotNull(ProductGroups.Find(store, g)));
        Assert.Empty(ProductGroups.Validate(store));
        Assert.All(store.Symbols, s => Assert.NotNull(s.Function));
        Assert.All(store.Symbols, s => Assert.True(
            store.FunctionTypes.Concat(FunctionTypes.BuiltIn).Single(t => t.Id == s.Function).Accepts(s.Pins.Select(p => p.Id)), s.Id.Value));
    }

    /// <summary>CR-54: a drawing with no parts yet must not ask for a plug on a battery's studs; and what a type says agrees with the parts of it.</summary>
    [Fact]
    public void TheKindsOfDevices_SayWhatWiresLandOn_AsTheirPartsDo()
    {
        var store = LibraryStore.Load([Repo.Library]);
        PortKind? Of(string type) => store.FunctionTypes.Single(t => t.Id == FunctionTypeId.Parse($"dcad/{type}")).Connection;

        Assert.Equal((PortKind.Stud, PortKind.Blade, PortKind.Blade), (Of("battery"), Of("fuse"), Of("coil")));
        Assert.Equal((null, null, null), (Of("lamp"), Of("solenoid"), Of("io-can")));
        // A kind may come both ways (an ATO fuse has blades, a MEGA fuse studs): what the type says is then one of them. Leads that
        // hang out are how one part comes, not its kind.
        var differing = store.Parts.Where(p => ProductGroups.KindOf(store, p.Group) == PartKind.Device && p.ConnectionPoints is [{ Kind: not PortKind.FlyingLead }] && p.Functions.Count > 0)
            .GroupBy(p => p.Functions[0].Type, p => p.ConnectionPoints[0].Kind)
            .Select(g => (Type: g.Key, Kinds: g.Distinct().Order().ToList(), Says: store.FunctionTypes.FirstOrDefault(t => t.Id == g.Key)?.Connection ?? PortKind.Connector))
            .Where(x => !x.Kinds.Contains(x.Says)).Select(x => $"{x.Type} says {x.Says}, its parts have {string.Join(", ", x.Kinds)}");
        Assert.Equal([], differing);
    }

    [Fact]
    public void TheFiles_AreWrittenBackByteForByte()
    {
        var functions = File.ReadAllBytes(FunctionsFile);
        var groups = File.ReadAllBytes(GroupsFile);

        Assert.Equal(Encoding.UTF8.GetString(functions), Encoding.UTF8.GetString(FunctionTypesFile.Write(FunctionTypesFile.Read(functions, FunctionsFile))));
        Assert.Equal(Encoding.UTF8.GetString(groups), Encoding.UTF8.GetString(ProductGroupsFile.Write(ProductGroupsFile.Read(groups, GroupsFile))));
    }

    [Fact]
    public async Task TheFiles_MatchTheirSchemas()
    {
        foreach (var (file, schema) in new[] { (FunctionsFile, "functions"), (GroupsFile, "product-groups"), (SymbolGroupsPath, "symbol-groups") })
        {
            var errors = (await JsonSchema.FromFileAsync(Path.Combine(Repo.Schemas, schema + ".schema.json"), TestContext.Current.CancellationToken))
                .Validate(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
            Assert.True(errors.Count == 0, $"{file}: {string.Join("; ", errors.Select(e => $"{e.Path} {e.Kind}"))}");
        }
    }

    [Fact]
    public void TheBundledSymbolGroups_PlaceEverySymbol_AndAreWrittenBackByteForByte()
    {
        var store = LibraryStore.Load([Repo.Library]);
        var groups = SymbolGroups.Of(store);

        Assert.Empty(groups.Problems);
        Assert.Equal([], store.Symbols.Where(s => groups.PlaceOf(s).Group == SymbolGroups.Other).Select(s => s.Id.Value));
        Assert.Equal([], store.FunctionTypes.Where(t => !Assert.Single(store.SymbolGroupLayers).Functions.ContainsKey(t.Id)).Select(t => t.Id.Value));
        Assert.All(groups.All.Values, g => Assert.True(g.Names.ContainsKey("en") && g.Names.ContainsKey("vi"), g.Id.Value));
        var file = File.ReadAllBytes(SymbolGroupsPath);
        Assert.Equal(Encoding.UTF8.GetString(file), Encoding.UTF8.GetString(SymbolGroupsFile.Write(SymbolGroupsFile.Read(file, SymbolGroupsPath))));
    }

    [Fact]
    public void ASymbolGroupsFile_KeepsEverythingItSays_InACanonicalOrder()
    {
        const string text = """{"formatVersion":1,"groups":[{"id":"t/b","parent":"/","order":2},{"id":"t/a","parent":"t/b","names":{"en":"A"}}],"functions":{"t/y":"t/a","t/x":"t/b"},"symbols":{"t/s":"t/a"},"hidden":["t/z","t/h"]}""";

        var layer = SymbolGroupsFile.Read(Encoding.UTF8.GetBytes(text), "symbol-groups.json");
        var again = SymbolGroupsFile.Read(SymbolGroupsFile.Write(layer), "symbol-groups.json");

        Assert.Equal(["t/a", "t/b"], again.Groups.Select(g => g.Id.Value));
        Assert.True(again.Groups[1].IsTopLevel);
        Assert.Equal(layer.Functions, again.Functions);
        Assert.Equal(layer.Symbols, again.Symbols);
        Assert.Equal(["t/h", "t/z"], again.Hidden.Select(h => h.Value));
    }

    [Theory]
    [InlineData("""{"formatVersion":1,"groups":[{"id":"t/a"},{"id":"t/a"}]}""")]
    [InlineData("""{"formatVersion":1,"groups":[{"id":"t/a","parent":"nowhere"}]}""")]
    [InlineData("""{"formatVersion":1,"functions":{"fuse":"t/a"}}""")]
    [InlineData("""{"formatVersion":1,"symbols":{"t/a":"protection"}}""")]
    public void ASymbolGroupsFileWithABadId_IsRejected(string text) =>
        Assert.Throws<JsonException>(() => SymbolGroupsFile.Read(Encoding.UTF8.GetBytes(text), "symbol-groups.json"));

    [Fact]
    public void AFunctionTypesFileFromBeforeSymbolGroups_StillReads_AndOnlyASourceKeepsWhatItsGroupSaid()
    {
        var types = FunctionTypesFile.Read(Encoding.UTF8.GetBytes("""{"formatVersion":1,"functions":[{"id":"t/coil","group":"coil","points":["A1","A2"]},{"id":"t/battery","group":"source","points":["+","-"]}]}"""), "functions.json");

        Assert.Equal([false, true], types.Select(t => t.Source));
        Assert.DoesNotContain("group", Encoding.UTF8.GetString(FunctionTypesFile.Write(types)), StringComparison.Ordinal);
    }

    [Fact]
    public void AGroupWithABadKind_IsRejected()
    {
        var bytes = Encoding.UTF8.GetBytes("""{"formatVersion":1,"groups":[{"id":"relay","kind":"Device"}]}""");

        Assert.Throws<JsonException>(() => ProductGroupsFile.Read(bytes, "product-groups.json"));
    }

    [Fact]
    public void ASymbolOfAnUnknownType_OrWithOtherPins_IsReported()
    {
        var root = Path.Combine(Path.GetTempPath(), "dcad-vocabulary-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "symbols", "t"));
            Directory.CreateDirectory(Path.Combine(root, ProjectLayout.FunctionsFolder));
            File.WriteAllText(Path.Combine(root, ProjectLayout.LibraryManifestFile), """{"formatVersion":1,"id":"t.lib","name":"T","version":"1"}""");
            File.WriteAllText(Path.Combine(root, ProjectLayout.FunctionsFolder, "t.json"), """{"formatVersion":1,"functions":[{"id":"t/coil","points":["A1","A2"]}]}""");
            File.WriteAllText(Path.Combine(root, "symbols", "t", "a.json"), Symbol("t/a", "t/coil", "A1", "X"));
            File.WriteAllText(Path.Combine(root, "symbols", "t", "b.json"), Symbol("t/b", "t/nothing", "1", "2"));

            var codes = LibraryStore.Load([root]).Issues.Select(i => i.Code).ToList();

            Assert.Contains("SYMBOL_FUNCTION_POINTS", codes);
            Assert.Contains("SYMBOL_FUNCTION_UNKNOWN", codes);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string Symbol(string id, string function, string pin1, string pin2) =>
        $$"""{"formatVersion":1,"id":"{{id}}","function":"{{function}}","pins":[{"id":"{{pin1}}","position":{"x":0,"y":0},"outward":"left"},{"id":"{{pin2}}","position":{"x":10,"y":0},"outward":"right"}],"revision":1}""";
}
