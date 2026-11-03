// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CORE-B5: part categories are an open value; plugins add namespaced ones.</summary>
public sealed class PartCategoryTests
{
    [Fact]
    public void IsDevice_IsFalseOnlyForWhatIsNeverADeviceOnItsOwn()
    {
        PartCategory[] parts = [PartCategory.ConnectorHousing, PartCategory.Terminal, PartCategory.Seal, PartCategory.WireType, PartCategory.Cable];

        Assert.All(parts, c => Assert.False(c.IsDevice));
        Assert.All(PartCategory.BuiltIn.Except(parts), c => Assert.True(c.IsDevice));
        Assert.True(PartCategory.Parse("dcad.panel/din-rail").IsDevice);
    }

    [Theory]
    [InlineData("relay")]
    [InlineData("connectorHousing")]
    [InlineData("dcad.panel/din-rail")]
    [InlineData("com.example_1/x")]
    public void TryParse_KeepsAValidValueAsWritten(string text)
    {
        Assert.True(PartCategory.TryParse(text, out var category));
        Assert.Equal(text, category.Value);
        Assert.Equal(text, category.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Relay")]
    [InlineData("1relay")]
    [InlineData("relayy")]
    [InlineData("wiretype")]
    [InlineData("din rail")]
    [InlineData("a/b/c")]
    [InlineData("a/")]
    [InlineData("/a")]
    [InlineData("A/din-rail")]
    [InlineData("dcad.panel/Din")]
    public void TryParse_RejectsAnythingElse(string? text)
    {
        Assert.False(PartCategory.TryParse(text, out var category));
        Assert.Equal(default, category);
    }

    [Fact]
    public void BuiltIn_ListsTheTwentyDistinctConstants()
    {
        Assert.Equal(20, PartCategory.BuiltIn.Count);
        Assert.Equal(20, PartCategory.BuiltIn.Distinct().Count());
        Assert.All(PartCategory.BuiltIn, c => Assert.True(PartCategory.TryParse(c.Value, out _)));
    }

    [Fact]
    public void Parse_EqualsTheConstant() =>
        Assert.Equal(PartCategory.Relay, PartCategory.Parse("relay"));

    [Fact]
    public void Parse_RejectsAnInvalidValue() =>
        Assert.Throws<FormatException>(() => PartCategory.Parse("Not Valid"));
}
