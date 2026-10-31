// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.App.Tests;

/// <summary>M5-T6: the tag pre-filled in the new-device dialog.</summary>
public sealed class DeviceTagSuggesterTests
{
    [Theory]
    [InlineData(PartCategory.Relay, "K1")]
    [InlineData(PartCategory.Lamp, "E1")]
    [InlineData(PartCategory.Fuse, "F1")]
    [InlineData(PartCategory.Ecu, "A1")]
    [InlineData(PartCategory.GroundPoint, "GP1")]
    [InlineData(PartCategory.Splice, "SP1")]
    [InlineData(PartCategory.InlineConnector, "X1")]
    public void Suggest_WithNoDevices_StartsAtOne(PartCategory category, string expected) =>
        Assert.Equal(expected, DeviceTagSuggester.Suggest(category, []));

    [Fact]
    public void Suggest_FollowsTheHighestNumberUsedWithThatPrefix()
    {
        Assert.Equal("K4", DeviceTagSuggester.Suggest(PartCategory.Relay, ["K1", "K3", "E7"]));
    }

    [Fact]
    public void Suggest_IgnoresTagsWhoseSuffixIsNotANumber()
    {
        Assert.Equal("K2", DeviceTagSuggester.Suggest(PartCategory.Relay, ["K1", "K1a", "KX", "K"]));
    }

    [Fact]
    public void Suggest_TreatsTagsCaseInsensitively_LikeTheValidator()
    {
        Assert.Equal("K3", DeviceTagSuggester.Suggest(PartCategory.Relay, ["k1", " K2 "]));
    }

    [Fact]
    public void Suggest_DoesNotConfuseALongerPrefixThatStartsWithTheSameLetter()
    {
        string[] tags = ["G1", "GP5"];

        Assert.Equal("G2", DeviceTagSuggester.Suggest(PartCategory.Battery, tags));
        Assert.Equal("GP6", DeviceTagSuggester.Suggest(PartCategory.GroundPoint, tags));
    }
}
