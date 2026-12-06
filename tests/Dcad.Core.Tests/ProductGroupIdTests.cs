// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>ADR 0023 §2: a product group id is a lower-case path of any depth, domain first; its parent is the path less its last segment.</summary>
public sealed class ProductGroupIdTests
{
    [Theory]
    [InlineData("electrical")]
    [InlineData("electrical/relays/mini")]
    [InlineData("dcad.panel/din-rail")]
    [InlineData("com.example_1/x/y/z")]
    public void TryParse_KeepsAValidValueAsWritten(string text)
    {
        Assert.True(ProductGroupId.TryParse(text, out var group));
        Assert.Equal(text, group.Value);
        Assert.Equal(text, group.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Relay")]
    [InlineData("1relay")]
    [InlineData("connectorHousing")]
    [InlineData("din rail")]
    [InlineData("a/")]
    [InlineData("/a")]
    [InlineData("a//b")]
    [InlineData("dcad.panel/Din")]
    public void TryParse_RejectsAnythingElse(string? text)
    {
        Assert.False(ProductGroupId.TryParse(text, out var group));
        Assert.Equal(default, group);
    }

    [Fact]
    public void AGroup_KnowsItsParent_ItsName_AndWhatItIsWithin()
    {
        var mini = ProductGroupId.Parse("electrical/relays/mini");

        Assert.Equal(ProductGroupId.Relay, mini.Parent);
        Assert.Equal("mini", mini.Name);
        Assert.Null(ProductGroupId.Parse("electrical").Parent);
        Assert.True(mini.IsWithin(ProductGroupId.Relay));
        Assert.True(mini.IsWithin(mini));
        Assert.False(ProductGroupId.Relay.IsWithin(mini));
        Assert.False(ProductGroupId.Parse("electrical/relays-x").IsWithin(ProductGroupId.Relay));
    }

    [Fact]
    public void BuiltIn_ListsTheTwentyDistinctConstants_AllUnderElectrical()
    {
        Assert.Equal(20, ProductGroupId.BuiltIn.Count);
        Assert.Equal(20, ProductGroupId.BuiltIn.Distinct().Count());
        Assert.All(ProductGroupId.BuiltIn, c => Assert.True(c.IsWithin(ProductGroupId.Parse("electrical"))));
    }

    [Fact]
    public void Parse_EqualsTheConstant() =>
        Assert.Equal(ProductGroupId.Relay, ProductGroupId.Parse("electrical/relays"));

    [Fact]
    public void Parse_RejectsAnInvalidValue() =>
        Assert.Throws<FormatException>(() => ProductGroupId.Parse("Not Valid"));
}
