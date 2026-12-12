// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>ADR 0018: libraries hold symbols; a part whose map cannot be applied is skipped and reported.</summary>
public sealed class LibrarySymbolStoreTests
{
    private const string Manifest = """{"formatVersion":1,"id":"my.lib","name":"Lib","version":"1.0.0"}""";
    private const string Coil = """{"formatVersion":1,"id":"my.ns/coil","pins":[{"id":"A1","position":{"x":0,"y":0},"outward":"left"}],"revision":1}""";

    private static string PartJson(string symbol) =>
        """{"formatVersion":1,"id":"x/relay","manufacturer":"X","mpn":"relay","group":"electrical/relays","completeness":"complete","revision":1,"connectionPoints":[{"id":"P","kind":"blade","pins":[{"id":"1"}]}],"functions":[{"id":"coil","type":"dcad/black-box","points":[{"point":"A1","port":"P","pin":"1"}],"symbol":"SYMBOL"}]}""".Replace("SYMBOL", symbol, StringComparison.Ordinal);

    private static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    [Fact]
    public void Load_ReadsSymbolsAndKeepsAPartThatUsesThem()
    {
        using var folder = new TempFolder();
        Write(folder.Path, "library.json", Manifest);
        Write(folder.Path, "symbols/my.ns/coil.json", Coil);
        Write(folder.Path, "parts/x/relay.json", PartJson("my.ns/coil"));

        var store = LibraryStore.Load([folder.Path]);

        Assert.Empty(store.Issues);
        Assert.True(store.TryGetSymbol(SymbolRef.Parse("my.ns/coil"), out var symbol));
        Assert.Equal("my.lib", symbol.SourceLibrary);
        Assert.True(store.TryGetPart(PartId.Parse("x/relay"), out _));
    }

    [Fact]
    public void Load_DropsAPartWhoseSymbolIsMissing()
    {
        using var folder = new TempFolder();
        Write(folder.Path, "library.json", Manifest);
        Write(folder.Path, "parts/x/relay.json", PartJson("my.ns/lost"));

        var store = LibraryStore.Load([folder.Path]);

        Assert.False(store.TryGetPart(PartId.Parse("x/relay"), out _));
        Assert.Contains(store.Issues, i => i.Code == "PART_INVALID" && i.Message.Contains("my.ns/lost", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_LetsAPartUseASymbolOfAnotherLibrary()
    {
        using var first = new TempFolder();
        using var second = new TempFolder();
        Write(first.Path, "library.json", Manifest);
        Write(first.Path, "parts/x/relay.json", PartJson("my.ns/coil"));
        Write(second.Path, "library.json", Manifest.Replace("my.lib", "other.lib", StringComparison.Ordinal));
        Write(second.Path, "symbols/my.ns/coil.json", Coil);

        Assert.True(LibraryStore.Load([first.Path, second.Path]).TryGetPart(PartId.Parse("x/relay"), out _));
    }

    [Fact]
    public void Load_UsesALowerCopyWhenAHigherPartsMapIsBroken()
    {
        using var first = new TempFolder();
        using var second = new TempFolder();
        Write(first.Path, "library.json", Manifest);
        Write(first.Path, "parts/x/relay.json", PartJson("my.ns/lost"));
        Write(second.Path, "library.json", Manifest.Replace("my.lib", "other.lib", StringComparison.Ordinal));
        Write(second.Path, "symbols/my.ns/coil.json", Coil);
        Write(second.Path, "parts/x/relay.json", PartJson("my.ns/coil"));

        var store = LibraryStore.Load([first.Path, second.Path]);

        Assert.True(store.TryGetPart(PartId.Parse("x/relay"), out var part));
        Assert.Equal("other.lib", part.SourceLibrary);
        Assert.Contains(store.Issues, i => i.Code == "PART_INVALID" && i.Message.Contains("my.ns/lost", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("symbols/my.ns/bad.json", "{", "SYMBOL_INVALID")]
    [InlineData("symbols/stray.json", "{}", "FILE_IGNORED")]
    [InlineData("symbols/my.ns/twice.json", """{"formatVersion":1,"id":"my.ns/twice","pins":[{"id":"A","position":{"x":0,"y":0},"outward":"left"},{"id":"A","position":{"x":0,"y":0},"outward":"left"}],"revision":1}""", "SYMBOL_INVALID")]
    [InlineData("symbols/my.ns/elsewhere.json", """{"formatVersion":1,"id":"my.ns/other","revision":1}""", "SYMBOL_PATH_MISMATCH")]
    public void Load_ReportsABadSymbolFile(string relative, string text, string code)
    {
        using var folder = new TempFolder();
        Write(folder.Path, "library.json", Manifest);
        Write(folder.Path, relative, text);

        Assert.Contains(LibraryStore.Load([folder.Path]).Issues, i => i.Code == code);
    }

    [Fact]
    public void Load_ReportsADifferentCopyInALowerLibrary()
    {
        using var first = new TempFolder();
        using var second = new TempFolder();
        Write(first.Path, "library.json", Manifest);
        Write(first.Path, "symbols/my.ns/coil.json", Coil);
        Write(second.Path, "library.json", Manifest.Replace("my.lib", "other.lib", StringComparison.Ordinal));
        Write(second.Path, "symbols/my.ns/coil.json", Coil.Replace(":1}", ":2}", StringComparison.Ordinal));

        var store = LibraryStore.Load([first.Path, second.Path]);

        Assert.Contains(store.Issues, i => i.Code == "SYMBOL_SHADOWED");
        Assert.True(store.TryGetSymbol(SymbolRef.Parse("my.ns/coil"), out var symbol));
        Assert.Equal(1, symbol.Revision);
    }

    [Fact]
    public void SymbolFile_RoundTrips()
    {
        var symbol = new LibrarySymbol
        {
            Id = SymbolRef.Parse("my.ns/coil"),
            Description = "Coil",
            Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", "Coil"), new KeyValuePair<string, string>("vi", "Cuộn dây")]),
            Function = FunctionTypeId.Parse("dcad/coil"),
            Keywords = ["relay", "rơ-le"],
            Palette = false,
            Graphics = [new LinePrimitive(new Point2(0, 0), new Point2(5, 0))],
            Pins = [new("A1", new Point2(0, 0), Direction.Left)],
            Anchors = [new(SymbolAnchorNames.Tag, new Point2(0, -5), HorizontalAlign.Center)],
            Revision = 3,
        };

        Assert.Equal(symbol, SymbolFile.Read(SymbolFile.Write(symbol), "symbols/my.ns/coil.json"));
    }
}
