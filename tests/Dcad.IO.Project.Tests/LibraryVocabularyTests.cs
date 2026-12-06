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
        foreach (var (file, schema) in new[] { (FunctionsFile, "functions"), (GroupsFile, "product-groups") })
        {
            var errors = (await JsonSchema.FromFileAsync(Path.Combine(Repo.Schemas, schema + ".schema.json"), TestContext.Current.CancellationToken))
                .Validate(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
            Assert.True(errors.Count == 0, $"{file}: {string.Join("; ", errors.Select(e => $"{e.Path} {e.Kind}"))}");
        }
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
