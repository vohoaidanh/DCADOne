// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Sdk.Canvas;

namespace Dcad.Sdk.Tests;

/// <summary>M4-T9: built-in tools registered through IToolContribution, same as a plugin tool would be.</summary>
public sealed class BuiltInToolContributionsTests
{
    [Fact]
    public void SelectToolContribution_CreatesASelectTool()
    {
        var contribution = new SelectToolContribution();

        Assert.IsType<SelectTool>(contribution.CreateTool());
        Assert.False(string.IsNullOrWhiteSpace(contribution.Id));
        Assert.False(string.IsNullOrWhiteSpace(contribution.DisplayName));
    }

    [Fact]
    public void MoveToolContribution_CreatesAMoveTool()
    {
        var contribution = new MoveToolContribution();

        Assert.IsType<MoveTool>(contribution.CreateTool());
    }

    [Fact]
    public void PlaceSymbolToolContribution_CreatesAPlaceSymbolTool()
    {
        var deviceId = new DeviceId(Guid.NewGuid());
        var contribution = new PlaceSymbolToolContribution(deviceId, () => new SymbolInstanceId(Guid.NewGuid()));

        Assert.IsType<PlaceSymbolTool>(contribution.CreateTool());
    }

    [Fact]
    public void WireToolContribution_CreatesAWireTool()
    {
        var contribution = new WireToolContribution(
            (a, b) => new Wire { Id = new WireId(Guid.NewGuid()), Number = "1", A = a, B = b, CsaMm2 = 0.5, Color = "RD" },
            () => new WireGraphicId(Guid.NewGuid()));

        Assert.IsType<WireTool>(contribution.CreateTool());
    }

    [Fact]
    public void EachContribution_CreatesAFreshToolInstance_OnEveryCall()
    {
        var contribution = new SelectToolContribution();

        var first = contribution.CreateTool();
        var second = contribution.CreateTool();

        Assert.NotSame(first, second);
    }
}
