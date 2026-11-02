// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas;

/// <summary>What a scroll bar shows along one axis, in millimetres (CV-03): <see cref="Value"/> is where the view starts.</summary>
public readonly record struct ScrollAxis(double Minimum, double Maximum, double ViewportSize, double Value);

/// <summary>
/// The view as two scroll bars over the paper: the range is the paper plus half a view around it, and grows to include the
/// view when it has been panned further. The vertical axis counts downwards, like the screen.
/// </summary>
public static class ViewScroll
{
    public static ScrollAxis Horizontal(Viewport viewport, Rect2 page)
    {
        var size = viewport.ScreenWidth / viewport.Zoom;
        var start = viewport.Center.X - size / 2;
        return Axis(start, size, page.MinX, page.MaxX);
    }

    public static ScrollAxis Vertical(Viewport viewport, Rect2 page)
    {
        var size = viewport.ScreenHeight / viewport.Zoom;
        var start = -(viewport.Center.Y + size / 2);
        return Axis(start, size, -page.MaxY, -page.MinY);
    }

    public static Viewport WithHorizontal(Viewport viewport, double value) =>
        viewport with { Center = new Point2(value + viewport.ScreenWidth / viewport.Zoom / 2, viewport.Center.Y) };

    public static Viewport WithVertical(Viewport viewport, double value) =>
        viewport with { Center = new Point2(viewport.Center.X, -value - viewport.ScreenHeight / viewport.Zoom / 2) };

    private static ScrollAxis Axis(double start, double size, double pageStart, double pageEnd)
    {
        var minimum = Math.Min(pageStart - size / 2, start);
        var end = Math.Max(pageEnd + size / 2, start + size);
        return new ScrollAxis(minimum, end - size, size, start);
    }
}
