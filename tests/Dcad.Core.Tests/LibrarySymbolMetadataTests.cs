// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CORE-F1 (S2b, SF-02): a symbol carries names, keywords and a palette flag; its group and I/O kind are its block's (ADR 0023 §8).</summary>
public sealed class LibrarySymbolMetadataTests
{
    private static readonly LibrarySymbol Fuse = new()
    {
        Id = SymbolRef.Parse("dcad.iec/fuse"),
        Description = "Fuse, blade",
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Fuse"), new KeyValuePair<string, string>("vi", "Cầu chì")]),
        Keywords = ["protection", "bảo vệ"],
        Pins = [new("1", new Point2(0, 0), Direction.Left), new("2", new Point2(15, 0), Direction.Right)],
    };

    [Fact]
    public void Defaults_AreNoNames_NoBlock_NoKeywords_InThePalette()
    {
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse("my.ns/x") };

        Assert.Empty(symbol.Names);
        Assert.Null(symbol.Function);
        Assert.Empty(symbol.Keywords);
        Assert.True(symbol.Palette);
    }

    [Fact]
    public void Metadata_IsValid() => Assert.Empty(SymbolValidator.Validate(Fuse));

    [Theory]
    [InlineData("EN")]
    [InlineData("eng")]
    [InlineData("e")]
    [InlineData("")]
    [InlineData("v1")]
    public void ALanguageCode_MustBeTwoLowerCaseLetters(string language)
    {
        var symbol = Fuse with { Names = ValueDictionary.Create([new KeyValuePair<string, string>(language, "x")]) };

        Assert.Contains(SymbolValidator.Validate(symbol), e => e.Code == "SYMBOL_NAME_LANGUAGE_INVALID");
    }

    [Fact]
    public void ASymbolsGroup_IsItsBlocks_AndANewPartOfItStartsInTheShallowestGroupThatStartsWithTheBlock()
    {
        var fuse = new FunctionDefinition { Id = FunctionTypeId.Parse("dcad/fuse"), Group = "protection", Points = ["1", "2"] };
        var catalog = new InMemoryPartCatalog(
            [],
            functionTypes: [fuse],
            productGroups:
            [
                new ProductGroup { Id = ProductGroupId.Parse("electrical/protection/fusible-link"), Functions = [fuse.Id] },
                new ProductGroup { Id = ProductGroupId.Parse("electrical/protection"), Functions = [fuse.Id] },
            ]);

        Assert.Equal(fuse, FunctionTypes.Find(catalog, fuse.Id));
        Assert.Equal(FunctionTypes.Splice, FunctionTypes.Find(catalog, FunctionTypes.Splice)!.Id);
        Assert.Null(FunctionTypes.Find(catalog, FunctionTypeId.Parse("x/none")));
        Assert.Equal("protection", FunctionTypes.GroupOf(catalog, Fuse with { Function = fuse.Id }));
        Assert.Equal("box", FunctionTypes.GroupOf(catalog, Fuse));
        Assert.Equal(ProductGroupId.Parse("electrical/protection"), ProductGroups.StartingWith(catalog, fuse.Id));
        Assert.Null(ProductGroups.StartingWith(catalog, FunctionTypes.Splice));
    }

    [Theory]
    [InlineData("vi", "Cầu chì")]
    [InlineData("en", "Fuse")]
    [InlineData("de", "Fuse")]
    public void DisplayName_PrefersTheLanguage_ThenEnglish(string language, string expected) =>
        Assert.Equal(expected, Fuse.DisplayName(language));

    [Fact]
    public void DisplayName_FallsBackToTheDescription_ThenTheIdsLastPart()
    {
        var plain = new LibrarySymbol { Id = SymbolRef.Parse("my.ns/valve"), Description = "Valve" };
        var bare = new LibrarySymbol { Id = SymbolRef.Parse("my.ns/valve") };

        Assert.Equal("Valve", plain.DisplayName("vi"));
        Assert.Equal("valve", bare.DisplayName("vi"));
    }
}
