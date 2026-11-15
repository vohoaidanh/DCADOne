// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Sdk.Ui;
using Xunit;

namespace Dcad.Sdk.Tests;

/// <summary>D-100: the drag-onto-a-page contract every module and plugin shares.</summary>
public sealed class PlacementTextTests
{
    [Fact]
    public void EachKind_ReadsBackAsItWasWritten()
    {
        var device = new DeviceId(Guid.Parse("3f2c0000-0000-0000-0000-000000000001"));

        Assert.Equal(new PlacementRef(Device: device), PlacementText.Read(PlacementText.Of(device)));
        Assert.Equal(new PlacementRef(Device: device, Role: "coil"), PlacementText.Read(PlacementText.Of(device, "coil")));
        Assert.Equal(PartId.Parse("ref/relay-x"), PlacementText.Read(PlacementText.Of(PartId.Parse("ref/relay-x"))).Part);
        Assert.Equal("dcad-part:ref/relay-x", PlacementText.Of(PartId.Parse("ref/relay-x")));
        Assert.True(SymbolRef.TryParse("dcad.iec/relay-coil", out var symbol));
        Assert.Equal(symbol, PlacementText.Read(PlacementText.Of(symbol)).Symbol);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("dcad-device:not-a-guid")]
    [InlineData("dcad-device:3f2c0000-0000-0000-0000-000000000001|")]
    [InlineData("dcad-part:")]
    public void AnythingElse_IsNone(string? text) => Assert.True(PlacementText.Read(text).IsNone);
}
