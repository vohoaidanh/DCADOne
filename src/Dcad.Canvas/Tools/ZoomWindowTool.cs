// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Tools;

/// <summary>Zoom window (docs/ui CV-02): drag a rectangle to zoom into. It changes no document and hands the rectangle back
/// when the button is released; a click, even one that slips a pixel or two, gives nothing to zoom into and is ignored.</summary>
public sealed class ZoomWindowTool(Action<Rect2> zoomInto) : ITool
{
    private const double MinimumDragPixels = 4;

    private Point2? _start;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = worldPoint;
        context.State.ShowSelectionBox(worldPoint, worldPoint);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_start is { } start)
        {
            context.State.ShowSelectionBox(start, worldPoint);
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_start is not { } start)
        {
            return;
        }

        Cancel(context);
        var window = Rect2.FromCorners(start, worldPoint);
        var zoom = context.State.Viewport.Zoom;
        if (window.Width * zoom >= MinimumDragPixels && window.Height * zoom >= MinimumDragPixels)
        {
            zoomInto(window);
        }
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = null;
        context.State.ToolPreview = null;
    }
}
