// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>A grip of a selected wire: an inner segment by the index of its first point (WR-10), or an end on a pin (WR-11).</summary>
public readonly record struct WireHandle(WireRenderItem Wire, int Segment, bool IsEnd, bool IsFirstEnd, Point2 Position);

/// <summary>Where the grips of a selected wire are; the renderer draws them and the select tool picks them (VS-05).</summary>
public static class WireHandles
{
    private const double ReachPixels = 6;

    public static IEnumerable<WireHandle> Of(WireRenderItem wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        var points = wire.Points;
        if (wire.StartOnPin)
        {
            yield return new WireHandle(wire, 0, IsEnd: true, IsFirstEnd: true, points[0]);
        }

        // The first and last segments are stubs with no grip: they follow their ends.
        for (var i = 1; i + 2 < points.Count; i++)
        {
            yield return new WireHandle(wire, i, IsEnd: false, IsFirstEnd: false, new Point2((points[i].X + points[i + 1].X) / 2, (points[i].Y + points[i + 1].Y) / 2));
        }

        if (wire.EndOnPin)
        {
            yield return new WireHandle(wire, points.Count - 1, IsEnd: true, IsFirstEnd: false, points[^1]);
        }
    }

    /// <summary>The wires of <paramref name="selected"/> drawn in <paramref name="scene"/>.</summary>
    public static IEnumerable<WireRenderItem> SelectedWires(Scene scene, IEnumerable<EntityRef> selected)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(selected);
        return selected.Where(s => s.Kind == EntityKind.Wire).SelectMany(scene.ItemsOf).OfType<WireRenderItem>();
    }

    /// <summary>The nearest grip of a selected wire within reach of <paramref name="point"/>; a segment grip goes before an end in the same spot.</summary>
    public static WireHandle? At(Scene scene, IEnumerable<EntityRef> selected, Point2 point, double zoom)
    {
        var reach = ReachPixels / zoom;
        WireHandle? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var wire in SelectedWires(scene, selected))
        {
            foreach (var handle in Of(wire))
            {
                var (dx, dy) = (handle.Position.X - point.X, handle.Position.Y - point.Y);
                var distance = (dx * dx) + (dy * dy);
                if (distance <= reach * reach && (distance < nearestDistance || (distance == nearestDistance && !handle.IsEnd)))
                {
                    nearest = handle;
                    nearestDistance = distance;
                }
            }
        }

        return nearest;
    }
}
