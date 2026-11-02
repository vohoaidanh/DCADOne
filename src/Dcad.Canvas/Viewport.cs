// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas;

/// <summary>
/// Maps world coordinates (millimetres, Y-up) to screen coordinates (pixels, Y-down) and back.
/// Pure math, no drawing. See docs/03-architecture.md section 4.
/// </summary>
public readonly record struct Viewport
{
    /// <summary>Zoom 100 %: real size on a 96 dpi screen, in pixels per millimetre (CV-02).</summary>
    public const double FullSizeZoom = 96 / 25.4;

    /// <summary>The lowest zoom, 5 % (CV-01).</summary>
    public const double MinZoom = FullSizeZoom * 0.05;

    /// <summary>The highest zoom, 3200 % (CV-01).</summary>
    public const double MaxZoom = FullSizeZoom * 32;

    /// <summary>World point shown at the center of the viewport.</summary>
    public Point2 Center { get; init; }

    /// <summary>Screen pixels per world millimetre.</summary>
    public double Zoom { get; init; }

    public double ScreenWidth { get; init; }

    public double ScreenHeight { get; init; }

    public Viewport(Point2 center, double zoom, double screenWidth, double screenHeight)
    {
        if (zoom <= 0 || double.IsNaN(zoom) || double.IsInfinity(zoom))
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "Zoom must be a finite positive number.");
        }

        Center = center;
        Zoom = zoom;
        ScreenWidth = screenWidth;
        ScreenHeight = screenHeight;
    }

    public Point2 WorldToScreen(Point2 world)
    {
        var dx = world.X - Center.X;
        var dy = world.Y - Center.Y;
        return new Point2(
            ScreenWidth / 2 + dx * Zoom,
            ScreenHeight / 2 - dy * Zoom);
    }

    public Point2 ScreenToWorld(Point2 screen)
    {
        var dx = screen.X - ScreenWidth / 2;
        var dy = screen.Y - ScreenHeight / 2;
        return new Point2(
            Center.X + dx / Zoom,
            Center.Y - dy / Zoom);
    }

    /// <summary>Returns a viewport zoomed by <paramref name="factor"/> while keeping the world point under <paramref name="screenPivot"/> fixed on screen.</summary>
    public Viewport ZoomAt(Point2 screenPivot, double factor)
    {
        if (factor <= 0 || double.IsNaN(factor) || double.IsInfinity(factor))
        {
            throw new ArgumentOutOfRangeException(nameof(factor), factor, "Zoom factor must be a finite positive number.");
        }

        var worldPivot = ScreenToWorld(screenPivot);
        var newZoom = Zoom * factor;

        var dx = screenPivot.X - ScreenWidth / 2;
        var dy = screenPivot.Y - ScreenHeight / 2;
        var newCenter = new Point2(
            worldPivot.X - dx / newZoom,
            worldPivot.Y + dy / newZoom);
        return this with { Center = newCenter, Zoom = newZoom };
    }

    /// <summary>Returns a viewport panned so that the world point under <paramref name="fromScreen"/> moves to <paramref name="toScreen"/>.</summary>
    public Viewport Pan(Point2 fromScreen, Point2 toScreen)
    {
        var dx = (toScreen.X - fromScreen.X) / Zoom;
        var dy = (toScreen.Y - fromScreen.Y) / Zoom;
        return this with { Center = new Point2(Center.X - dx, Center.Y + dy) };
    }

    /// <summary>Returns a viewport centered on <paramref name="worldRect"/>, zoomed to fit it with a margin, preserving the current screen size.</summary>
    public Viewport FitToRect(Rect2 worldRect, double marginFraction = 0.05)
    {
        if (marginFraction < 0 || marginFraction >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(marginFraction), marginFraction, "Margin fraction must be in [0, 1).");
        }

        var center = new Point2((worldRect.MinX + worldRect.MaxX) / 2, (worldRect.MinY + worldRect.MaxY) / 2);
        var usableWidth = ScreenWidth * (1 - 2 * marginFraction);
        var usableHeight = ScreenHeight * (1 - 2 * marginFraction);

        var zoomX = worldRect.Width > 0 ? usableWidth / worldRect.Width : double.PositiveInfinity;
        var zoomY = worldRect.Height > 0 ? usableHeight / worldRect.Height : double.PositiveInfinity;
        var zoom = Math.Min(zoomX, zoomY);
        if (double.IsInfinity(zoom) || zoom <= 0)
        {
            zoom = Zoom;
        }

        return this with { Center = center, Zoom = Math.Clamp(zoom, MinZoom, MaxZoom) };
    }
}
