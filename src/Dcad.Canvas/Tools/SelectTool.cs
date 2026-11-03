// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;

namespace Dcad.Canvas.Tools;

/// <summary>
/// Click to select the topmost (smallest-bounds) item under the pointer; drag to select by window
/// (left-to-right: only fully enclosed items) or crossing (right-to-left: anything touched).
/// </summary>
public sealed class SelectTool : ITool
{
    private const double ClickToleranceMm = 0.01;
    private const double HitTestRadiusMm = 0.5;
    private const double HitTestRadiusPixels = 4;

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
        if (_start is not { } start)
        {
            return;
        }

        context.State.ShowSelectionBox(start, worldPoint);
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_start is not { } start)
        {
            return;
        }

        _start = null;
        context.State.ToolPreview = null;

        if (Math.Abs(worldPoint.X - start.X) < ClickToleranceMm && Math.Abs(worldPoint.Y - start.Y) < ClickToleranceMm)
        {
            var hit = HitTest(context.Scene, start, context.State.Viewport.Zoom);
            context.State.ReplaceSelection(hit is { } item ? [item.Owner] : []);
            return;
        }

        var rect = Rect2.FromCorners(start, worldPoint);
        var window = worldPoint.X >= start.X;
        var touchedOwners = context.Scene.Index.Query(rect).Select(i => i.Owner).Distinct();

        HashSet<RenderOwner> owners;
        if (window)
        {
            // Window-select is an all-or-nothing entity test: union every item owned by a touched
            // entity (not just the ones the query happened to return) before checking containment,
            // otherwise a single small item (e.g. a pin marker) inside the rect could select an
            // entity whose other geometry (e.g. its symbol box) sticks out of it.
            var touchedSet = touchedOwners.ToHashSet();
            var boundsByOwner = new Dictionary<RenderOwner, Rect2>();
            foreach (var item in context.Scene.Items)
            {
                if (!touchedSet.Contains(item.Owner))
                {
                    continue;
                }

                boundsByOwner[item.Owner] = boundsByOwner.TryGetValue(item.Owner, out var existing) ? existing.Union(item.Bounds) : item.Bounds;
            }

            owners = touchedSet
                .Where(o => boundsByOwner.TryGetValue(o, out var bounds)
                    && rect.MinX <= bounds.MinX && bounds.MaxX <= rect.MaxX
                    && rect.MinY <= bounds.MinY && bounds.MaxY <= rect.MaxY)
                .ToHashSet();
        }
        else
        {
            owners = touchedOwners.ToHashSet();
        }

        context.State.ReplaceSelection(owners);
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = null;
        context.State.ToolPreview = null;
    }

    /// <summary>The item a click at <paramref name="point"/> picks: the smallest-bounds item within the 0.5 mm pick
    /// radius, or null. A wire must be near its own line: the bounds of one with a corner are mostly empty paper.</summary>
    /// <param name="scene">What is drawn.</param>
    /// <param name="point">Where the pointer is.</param>
    /// <param name="zoom">The view's zoom: the reach is at least <see cref="HitTestRadiusPixels"/> on screen, or a wire takes a
    /// 1 px aim when the whole page is in view.</param>
    public static RenderItem? HitTest(Scene scene, Point2 point, double zoom)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var radius = Math.Max(HitTestRadiusMm, HitTestRadiusPixels / zoom);
        var probe = new Rect2(point.X - radius, point.Y - radius, point.X + radius, point.Y + radius);
        RenderItem? best = null;
        var bestArea = double.PositiveInfinity;
        foreach (var item in scene.Index.Query(probe))
        {
            if (!item.Bounds.Intersects(probe) || (item is WireRenderItem wire && !IsNearLine(wire, point, radius)))
            {
                continue;
            }

            var area = item.Bounds.Width * item.Bounds.Height;
            if (area < bestArea)
            {
                bestArea = area;
                best = item;
            }
        }

        return best;
    }

    private static bool IsNearLine(WireRenderItem wire, Point2 point, double radius)
    {
        for (var i = 0; i < wire.Points.Count - 1; i++)
        {
            var onSegment = WireHitTest.ClosestPointOnSegment(point, wire.Points[i], wire.Points[i + 1]);
            var dx = point.X - onSegment.X;
            var dy = point.Y - onSegment.Y;
            if (dx * dx + dy * dy <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }
}
