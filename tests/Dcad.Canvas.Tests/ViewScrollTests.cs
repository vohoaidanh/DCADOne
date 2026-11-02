// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Tools;
using Dcad.Core;

namespace Dcad.Canvas.Tests;

/// <summary>U3.1 slice b: the view's limits and its scroll bars (docs/ui CV-01, CV-02, CV-03).</summary>
public sealed class ViewScrollTests
{
    private static readonly Rect2 Page = new(0, 0, 400, 300);

    private static Viewport View(Point2 center, double zoom = 1) => new(center, zoom, 200, 100);

    [Fact]
    public void TheLimits_Are5And3200PercentOfRealSize()
    {
        Assert.Equal(96 / 25.4, Viewport.FullSizeZoom);
        Assert.Equal(Viewport.FullSizeZoom * 0.05, Viewport.MinZoom);
        Assert.Equal(Viewport.FullSizeZoom * 32, Viewport.MaxZoom);
    }

    [Fact]
    public void AFit_StaysWithinTheLimits()
    {
        var view = View(Point2.Origin);

        Assert.Equal(Viewport.MaxZoom, view.FitToRect(new Rect2(0, 0, 0.001, 0.001)).Zoom);
        Assert.Equal(Viewport.MinZoom, view.FitToRect(new Rect2(0, 0, 1e7, 1e7)).Zoom);
    }

    [Fact]
    public void TheRange_IsThePagePlusHalfAView()
    {
        var view = View(new Point2(200, 150));

        Assert.Equal(new ScrollAxis(-100, 300, 200, 100), ViewScroll.Horizontal(view, Page));
        Assert.Equal(new ScrollAxis(-350, -50, 100, -200), ViewScroll.Vertical(view, Page));
    }

    [Fact]
    public void TheRange_GrowsToTheView_WhenPannedFarAway()
    {
        var view = View(new Point2(5000, -5000));

        Assert.Equal(4900, ViewScroll.Horizontal(view, Page).Value);
        Assert.Equal(4900, ViewScroll.Horizontal(view, Page).Maximum);
        Assert.Equal(ViewScroll.Vertical(view, Page).Maximum, ViewScroll.Vertical(view, Page).Value);
    }

    [Fact]
    public void AScrollValue_GivesTheViewBack()
    {
        var view = View(new Point2(123, 45), zoom: 2);

        Assert.Equal(view, ViewScroll.WithHorizontal(view, ViewScroll.Horizontal(view, Page).Value));
        Assert.Equal(view, ViewScroll.WithVertical(view, ViewScroll.Vertical(view, Page).Value));
    }

    [Fact]
    public void ScrollingDown_LooksLower()
    {
        var view = View(new Point2(200, 150));
        var axis = ViewScroll.Vertical(view, Page);

        Assert.True(ViewScroll.WithVertical(view, axis.Value + 10).Center.Y < view.Center.Y);
    }

    [Fact]
    public void ZoomWindow_HandsBackTheDraggedRectangle_NotAClick()
    {
        var state = new Interaction.InteractionState(View(Point2.Origin));
        var context = new ToolContext { Document = Dcad.Core.Model.ProjectDocument.Create("T", DateTimeOffset.UtcNow), SheetId = SheetId.New(), Scene = new Rendering.Scene([]), State = state };
        Rect2? window = null;
        var tool = new ZoomWindowTool(rect => window = rect);

        tool.PointerDown(context, new Point2(10, 10));
        tool.PointerUp(context, new Point2(10, 10));
        Assert.Null(window);

        tool.PointerDown(context, new Point2(30, 40));
        tool.PointerMove(context, new Point2(10, 10));
        Assert.True(state.ToolPreviewIsBox);
        tool.PointerUp(context, new Point2(10, 10));

        Assert.Equal(new Rect2(10, 10, 30, 40), window);
        Assert.Null(state.ToolPreview);
    }

    [Fact]
    public void ZoomWindow_TakesAOnePixelSlipForAClick()
    {
        var state = new Interaction.InteractionState(View(Point2.Origin));
        var context = new ToolContext { Document = Dcad.Core.Model.ProjectDocument.Create("T", DateTimeOffset.UtcNow), SheetId = SheetId.New(), Scene = new Rendering.Scene([]), State = state };
        Rect2? window = null;
        var tool = new ZoomWindowTool(rect => window = rect);

        tool.PointerDown(context, new Point2(10, 10));
        tool.PointerUp(context, new Point2(11, 11)); // zoom 1: one pixel per millimetre

        Assert.Null(window);
    }
}
