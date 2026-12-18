// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.App.Tests;

/// <summary>M5-T6: the tag pre-filled in the new-device dialog.</summary>
public sealed class DeviceTagSuggesterTests
{
    private static Part PartOf(string category, string? prefix = null) => new()
    {
        Id = PartId.Parse("test/p"),
        Manufacturer = "Test",
        Mpn = "p",
        Group = ProductGroupId.Parse(category),
        TagPrefix = prefix,
    };

    [Fact]
    public void Suggest_ForAPart_UsesItsTagPrefix_ElseTheCategorys()
    {
        Assert.Equal("R1", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, PartOf("electrical/other", "R"), []));
        Assert.Equal("R3", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, PartOf("electrical/other", "R"), ["R1", "R2", "A9"]));
        Assert.Equal("F1", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, PartOf("electrical/protection"), []));
        Assert.Equal("Q1", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, PartOf("electrical/protection", "Q"), ["F1"]));
        Assert.Equal("A1", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, PartOf("electrical/other"), []));
    }

    [Theory]
    [InlineData("electrical/relays", "K1")]
    [InlineData("electrical/loads/lamp", "E1")]
    [InlineData("electrical/protection/fuse-ato", "F1")]
    [InlineData("electrical/control/ecu", "A1")]
    [InlineData("electrical/connection/ground-point", "GP1")]
    [InlineData("electrical/connection/splice", "SP1")]
    [InlineData("electrical/connection/inline-connector", "X1")]
    [InlineData("dcad.panel/din-rail", "A1")]
    public void Suggest_WithNoDevices_StartsAtOne(string category, string expected) =>
        Assert.Equal(expected, DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, ProductGroupId.Parse(category), []));

    [Fact]
    public void Suggest_FollowsTheHighestNumberUsedWithThatPrefix()
    {
        Assert.Equal("K4", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, ProductGroupId.Relay, ["K1", "K3", "E7"]));
    }

    [Fact]
    public void Suggest_IgnoresTagsWhoseSuffixIsNotANumber()
    {
        Assert.Equal("K2", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, ProductGroupId.Relay, ["K1", "K1a", "KX", "K"]));
    }

    [Fact]
    public void Suggest_TreatsTagsCaseInsensitively_LikeTheValidator()
    {
        Assert.Equal("K3", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, ProductGroupId.Relay, ["k1", " K2 "]));
    }

    [Fact]
    public void Suggest_DoesNotConfuseALongerPrefixThatStartsWithTheSameLetter()
    {
        string[] tags = ["G1", "GP5"];

        Assert.Equal("G2", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, ProductGroupId.Battery, tags));
        Assert.Equal("GP6", DeviceTagSuggester.Suggest(InMemoryPartCatalog.Empty, ProductGroupId.GroundPoint, tags));
    }
}
