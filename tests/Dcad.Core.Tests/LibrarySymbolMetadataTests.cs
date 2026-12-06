// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CORE-F1 (S2b, SF-02): a symbol carries names, a category, keywords and a palette flag.</summary>
public sealed class LibrarySymbolMetadataTests
{
    private static readonly LibrarySymbol Fuse = new()
    {
        Id = SymbolRef.Parse("dcad.iec/fuse"),
        Description = "Fuse, blade",
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Fuse"), new KeyValuePair<string, string>("vi", "Cầu chì")]),
        Category = ProductGroupId.Fuse,
        Keywords = ["protection", "bảo vệ"],
        Pins = [new("1", new Point2(0, 0), Direction.Left), new("2", new Point2(15, 0), Direction.Right)],
    };

    [Fact]
    public void Defaults_AreNoNames_NoCategory_NoKeywords_InThePalette()
    {
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse("my.ns/x") };

        Assert.Empty(symbol.Names);
        Assert.Null(symbol.Category);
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
    public void ADefaultCategory_IsInvalid() =>
        Assert.Contains(SymbolValidator.Validate(Fuse with { Category = default(ProductGroupId) }), e => e.Code == "SYMBOL_CATEGORY_INVALID");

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
