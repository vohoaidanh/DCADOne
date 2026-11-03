// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>A wire drawing under the pointer: which wire, and the nearest point on its drawn path.</summary>
public readonly record struct WireHit(WireId Wire, Point2 PointOnWire, double Distance);

/// <summary>Finds the drawn wire nearest to a point, within a tolerance given in screen pixels (like <see cref="Interaction.SnapEngine"/>).</summary>
public static class WireHitTest
{
    public static WireHit? Nearest(Scene scene, Point2 point, Viewport viewport, double toleranceScreenPx = 8)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var radius = toleranceScreenPx / viewport.Zoom;
        var probe = new Rect2(point.X - radius, point.Y - radius, point.X + radius, point.Y + radius);
        WireHit? best = null;
        foreach (var item in scene.Index.Query(probe))
        {
            if (item is not WireRenderItem wire || wire.Owner.Kind != EntityKind.Wire)
            {
                continue;
            }

            for (var i = 0; i < wire.Points.Count - 1; i++)
            {
                var onSegment = ClosestPointOnSegment(point, wire.Points[i], wire.Points[i + 1]);
                var distance = Distance(point, onSegment);
                if (distance <= radius && (best is null || distance < best.Value.Distance))
                {
                    best = new WireHit(new WireId(wire.Owner.Id), onSegment, distance);
                }
            }
        }

        return best;
    }

    internal static Point2 ClosestPointOnSegment(Point2 p, Point2 a, Point2 b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var lengthSq = dx * dx + dy * dy;
        if (lengthSq == 0)
        {
            return a;
        }

        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSq, 0, 1);
        return new Point2(a.X + t * dx, a.Y + t * dy);
    }

    private static double Distance(Point2 a, Point2 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
