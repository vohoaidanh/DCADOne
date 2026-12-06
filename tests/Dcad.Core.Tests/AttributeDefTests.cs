// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CORE-B7 (PE-09): the definition of a part attribute - which categories have it, its name, its value rule.</summary>
public sealed class AttributeDefTests
{
    private static readonly AttributeDef Rating = new("ratingA", AttributeKind.Number)
    {
        Quantity = "current",
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Rated current"), new KeyValuePair<string, string>("vi", "Dòng định mức")]),
        Categories = [ProductGroupId.Fuse],
        Required = true,
    };

    [Fact]
    public void AppliesTo_TheCategoriesItNames()
    {
        Assert.True(Rating.AppliesTo(ProductGroupId.Fuse));
        Assert.False(Rating.AppliesTo(ProductGroupId.Relay));
    }

    [Fact]
    public void NameIn_TheLanguage_ElseEnglish_ElseTheKey()
    {
        Assert.Equal("Dòng định mức", Rating.NameIn("vi"));
        Assert.Equal("Rated current", Rating.NameIn("de"));
        Assert.Equal("x", new AttributeDef("x", AttributeKind.Text).NameIn("vi"));
    }

    [Theory]
    [InlineData("20", "20")]
    [InlineData(" 7,5 ", "7.5")]
    [InlineData("15 A", "15")]
    [InlineData("15A", "15")]
    [InlineData("20 mA", "0.02")]
    [InlineData("", "")]
    public void ANumber_IsStoredInvariant_WithoutItsUnit(string typed, string stored) =>
        Assert.Equal(stored, Rating.ParseValue(typed));

    [Theory]
    [InlineData("twenty")]
    [InlineData("15 V")]
    public void ANumberThatIsNot_IsRefused(string typed) => Assert.Null(Rating.ParseValue(typed));

    [Fact]
    public void AStoredNumber_IsShownInTheUnitThatReadsBest_OrTheDefinitionsOwn()
    {
        Assert.Equal("20 mA", Rating.FormatValue("0.02"));
        Assert.Equal("0.02 A", (Rating with { DisplayUnit = "A" }).FormatValue("0.02"));
        Assert.Equal("A", Rating.UnitLabel());
        Assert.Null(new AttributeDef("count", AttributeKind.Number).UnitLabel());
    }

    [Fact]
    public void AChoice_TakesOnlyItsChoices_AndAText_Anything()
    {
        var mounting = new AttributeDef("mounting", AttributeKind.Choice) { Choices = ["socket", "pcb"] };

        Assert.Equal("pcb", mounting.ParseValue("pcb"));
        Assert.Null(mounting.ParseValue("wall"));
        Assert.Equal("12 V", new AttributeDef("coilVoltage", AttributeKind.Text).ParseValue(" 12 V "));
    }
}
