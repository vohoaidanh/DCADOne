// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T1: viewport world↔screen transforms (docs/03-architecture.md section 4).</summary>
public sealed class ViewportTests
{
    private static Viewport NewViewport() => new(new Point2(10, 20), 2.5, 800, 600);

    [Theory]
    [InlineData(10, 20)]
    [InlineData(0, 0)]
    [InlineData(-37.5, 123.25)]
    public void WorldToScreen_ThenScreenToWorld_RoundTrips(double x, double y)
    {
        var viewport = NewViewport();
        var world = new Point2(x, y);

        var screen = viewport.WorldToScreen(world);
        var back = viewport.ScreenToWorld(screen);

        Assert.Equal(world.X, back.X, 1e-9);
        Assert.Equal(world.Y, back.Y, 1e-9);
    }

    [Fact]
    public void WorldToScreen_CenterMapsToScreenCenter()
    {
        var viewport = NewViewport();

        var screen = viewport.WorldToScreen(viewport.Center);

        Assert.Equal(viewport.ScreenWidth / 2, screen.X, 1e-9);
        Assert.Equal(viewport.ScreenHeight / 2, screen.Y, 1e-9);
    }

    [Fact]
    public void WorldToScreen_YAxisIsFlipped()
    {
        var viewport = new Viewport(Point2.Origin, 1, 800, 600);

        var above = viewport.WorldToScreen(new Point2(0, 10));
        var below = viewport.WorldToScreen(new Point2(0, -10));

        Assert.True(above.Y < viewport.ScreenHeight / 2);
        Assert.True(below.Y > viewport.ScreenHeight / 2);
    }

    [Fact]
    public void ZoomAt_KeepsPivotFixedOnScreen()
    {
        var viewport = NewViewport();
        var pivot = new Point2(300, 150);
        var worldUnderPivotBefore = viewport.ScreenToWorld(pivot);

        var zoomed = viewport.ZoomAt(pivot, 2.0);

        var worldUnderPivotAfter = zoomed.ScreenToWorld(pivot);
        Assert.Equal(worldUnderPivotBefore.X, worldUnderPivotAfter.X, 1e-9);
        Assert.Equal(worldUnderPivotBefore.Y, worldUnderPivotAfter.Y, 1e-9);
        Assert.Equal(viewport.Zoom * 2.0, zoomed.Zoom, 1e-9);
    }

    [Fact]
    public void ZoomAt_RejectsNonPositiveFactor()
    {
        var viewport = NewViewport();

        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.ZoomAt(Point2.Origin, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.ZoomAt(Point2.Origin, -1));
    }

    [Fact]
    public void Pan_MovesWorldPointUnderCursorByTheDraggedScreenDelta()
    {
        var viewport = NewViewport();
        var from = new Point2(100, 100);
        var to = new Point2(140, 80);
        var worldUnderFrom = viewport.ScreenToWorld(from);

        var panned = viewport.Pan(from, to);

        var worldUnderTo = panned.ScreenToWorld(to);
        Assert.Equal(worldUnderFrom.X, worldUnderTo.X, 1e-9);
        Assert.Equal(worldUnderFrom.Y, worldUnderTo.Y, 1e-9);
    }

    [Fact]
    public void FitToRect_CentersOnRectAndFillsScreen()
    {
        var viewport = new Viewport(Point2.Origin, 1, 800, 400);
        var rect = new Rect2(0, 0, 100, 50);

        var fitted = viewport.FitToRect(rect, marginFraction: 0);

        Assert.Equal(50, fitted.Center.X, 1e-9);
        Assert.Equal(25, fitted.Center.Y, 1e-9);
        // Width-constrained: 800 / 100 = 8 vs 400 / 50 = 8 (same here); corners must land on screen edges.
        var topLeft = fitted.WorldToScreen(new Point2(0, 50));
        var bottomRight = fitted.WorldToScreen(new Point2(100, 0));
        Assert.Equal(0, topLeft.X, 1e-6);
        Assert.Equal(0, topLeft.Y, 1e-6);
        Assert.Equal(800, bottomRight.X, 1e-6);
        Assert.Equal(400, bottomRight.Y, 1e-6);
    }

    [Fact]
    public void FitToRect_UsesTighterAxisWhenAspectRatiosDiffer()
    {
        var viewport = new Viewport(Point2.Origin, 1, 800, 600);
        var tallRect = new Rect2(0, 0, 10, 600);

        var fitted = viewport.FitToRect(tallRect, marginFraction: 0);

        // Height-constrained: 600 / 600 = 1 vs width 800 / 10 = 80; must pick the smaller zoom.
        Assert.Equal(1.0, fitted.Zoom, 1e-9);
    }

    [Fact]
    public void Constructor_RejectsNonPositiveZoom()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Viewport(Point2.Origin, 0, 800, 600));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Viewport(Point2.Origin, -1, 800, 600));
    }
}
