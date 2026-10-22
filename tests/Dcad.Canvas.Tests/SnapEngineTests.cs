// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T6: snap priority and tolerance (docs/03-architecture.md section 4).</summary>
public sealed class SnapEngineTests
{
    private static Viewport ViewportAt(double zoom) => new(Point2.Origin, zoom, 800, 600);

    private static RenderOwner AnyOwner => new(RenderOwnerKind.SymbolInstance, Guid.NewGuid());

    [Fact]
    public void Snap_PrefersPinOverEndpointOverMidpointOverGrid_WhenAllAreEquidistant()
    {
        // A pin and a wire endpoint both sit exactly at the probe point; the pin must win.
        var probe = new Point2(10, 10);
        var pin = new PinMarkerRenderItem { Owner = AnyOwner, Bounds = new Rect2(10, 10, 10, 10), Pin = new("X1", "1"), Position = probe };
        var wire = new WireRenderItem { Owner = AnyOwner, Bounds = new Rect2(10, 10, 20, 10), Points = ValueList.From([probe, new Point2(20, 10)]) };
        var scene = new Scene([pin, wire]);
        var engine = new SnapEngine();

        var result = engine.Snap(probe, ViewportAt(10), scene);

        Assert.Equal(SnapKind.Pin, result?.Kind);
        Assert.Equal(probe, result?.WorldPoint);
    }

    [Fact]
    public void Snap_PrefersEndpointOverMidpoint()
    {
        // Endpoint at (10,10), midpoint of the same wire at (15,10); probe exactly between is closer
        // to the midpoint, but with endpoint and midpoint both within tolerance, endpoint still wins.
        var wire = new WireRenderItem { Owner = AnyOwner, Bounds = new Rect2(10, 10, 20, 10), Points = ValueList.From([new Point2(10, 10), new Point2(20, 10)]) };
        var scene = new Scene([wire]);
        var engine = new SnapEngine { ToleranceScreenPx = 100 };

        var result = engine.Snap(new Point2(14, 10), ViewportAt(1), scene);

        Assert.Equal(SnapKind.Endpoint, result?.Kind);
        Assert.Equal(new Point2(10, 10), result?.WorldPoint);
    }

    [Fact]
    public void Snap_FallsBackToMidpoint_WhenNoPinOrEndpointIsCloser()
    {
        var wire = new WireRenderItem { Owner = AnyOwner, Bounds = new Rect2(0, 0, 20, 0), Points = ValueList.From([new Point2(0, 0), new Point2(20, 0)]) };
        var scene = new Scene([wire]);
        // Default 8 px tolerance (= 8 mm at zoom 1): the endpoints are ~10 mm away (out of range),
        // but the midpoint is 0.1 mm away (in range), so only the midpoint candidate is considered.
        var engine = new SnapEngine();

        var result = engine.Snap(new Point2(10, 0.1), ViewportAt(1), scene);

        Assert.Equal(SnapKind.Midpoint, result?.Kind);
        Assert.Equal(new Point2(10, 0), result?.WorldPoint);
    }

    [Fact]
    public void Snap_FallsBackToGrid_WhenNothingIsWithinTolerance()
    {
        var scene = new Scene([]);
        var engine = new SnapEngine { GridSpacingMm = 2.5, ToleranceScreenPx = 8 };

        var result = engine.Snap(new Point2(11, 4), ViewportAt(1), scene);

        Assert.Equal(SnapKind.Grid, result?.Kind);
        Assert.Equal(new Point2(10, 5), result?.WorldPoint);
    }

    [Fact]
    public void Snap_ToleranceIsInScreenPixels_SoItShrinksInWorldUnitsWhenZoomedIn()
    {
        var pin = new PinMarkerRenderItem { Owner = AnyOwner, Bounds = new Rect2(0, 0, 0, 0), Pin = new("X1", "1"), Position = Point2.Origin };
        var scene = new Scene([pin]);
        var engine = new SnapEngine { ToleranceScreenPx = 8 };

        // At zoom 1, 8 px tolerance = 8 mm in world space: a probe 5 mm away is within tolerance.
        var atLowZoom = engine.Snap(new Point2(5, 0), ViewportAt(1), scene);
        // At zoom 10, 8 px tolerance = 0.8 mm in world space: the same 5 mm probe is now out of range.
        var atHighZoom = engine.Snap(new Point2(5, 0), ViewportAt(10), scene);

        Assert.Equal(SnapKind.Pin, atLowZoom?.Kind);
        Assert.Equal(SnapKind.Grid, atHighZoom?.Kind);
    }

    [Fact]
    public void Snap_WithObjectSnapOff_IgnoresPins_AndUsesTheGrid()
    {
        var pin = new PinMarkerRenderItem { Owner = AnyOwner, Bounds = new Rect2(1, 1, 1, 1), Pin = new("X1", "1"), Position = new Point2(1, 1) };
        var engine = new SnapEngine { SnapToObjects = false, GridSpacingMm = 2.5 };

        var result = engine.Snap(new Point2(1.2, 1.2), ViewportAt(1), new Scene([pin]));

        Assert.Equal(SnapKind.Grid, result?.Kind);
        Assert.Equal(new Point2(0, 0), result?.WorldPoint);
    }

    [Fact]
    public void Snap_WithGridSnapOff_StillSnapsToObjects_ButReturnsNullInEmptySpace()
    {
        var pin = new PinMarkerRenderItem { Owner = AnyOwner, Bounds = new Rect2(0, 0, 0, 0), Pin = new("X1", "1"), Position = Point2.Origin };
        var engine = new SnapEngine { SnapToGrid = false };
        var scene = new Scene([pin]);

        Assert.Equal(SnapKind.Pin, engine.Snap(new Point2(1, 0), ViewportAt(1), scene)?.Kind);
        Assert.Null(engine.Snap(new Point2(50, 50), ViewportAt(1), scene));
    }

    [Fact]
    public void Snap_WithBothOff_ReturnsNull()
    {
        var engine = new SnapEngine { SnapToGrid = false, SnapToObjects = false };

        Assert.Null(engine.Snap(new Point2(1, 1), ViewportAt(1), new Scene([])));
    }
}
