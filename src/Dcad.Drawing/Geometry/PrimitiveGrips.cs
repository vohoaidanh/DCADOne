// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>
/// ADR 0022 / CR-35 step 6: the grips of a primitive - the points a selected shape is reshaped by - what dragging one makes of the shape,
/// and the shape's outline (a drag's preview, picking an unfilled shape by its edge). One place for every host: the drawing controller
/// and the schematic page's shapes (<c>Dcad.Canvas.Rendering.ShapeHandles</c>) both read it.
/// <para>A line has its two ends; a rectangle, an ellipse and a circle the four corners of their box (corner i is opposite corner
/// i + 2); a polyline its points; an arc its start, its end and the middle of its curve. A text and a path have none.</para>
/// </summary>
public static class PrimitiveGrips
{
    private const int EllipseSteps = 48;

    /// <summary>The grip points of a primitive, in order (see <see cref="Moved"/>).</summary>
    public static IReadOnlyList<Point2> Points(Primitive primitive) => primitive switch
    {
        LinePrimitive line => [line.From, line.To],
        RectanglePrimitive rect => Corners(rect.Corner1, rect.Corner2),
        EllipsePrimitive ellipse => Corners(new Point2(ellipse.Center.X - ellipse.RadiusX, ellipse.Center.Y - ellipse.RadiusY), new Point2(ellipse.Center.X + ellipse.RadiusX, ellipse.Center.Y + ellipse.RadiusY)),
        CirclePrimitive circle => Corners(new Point2(circle.Center.X - circle.Radius, circle.Center.Y - circle.Radius), new Point2(circle.Center.X + circle.Radius, circle.Center.Y + circle.Radius)),
        PolylinePrimitive polyline => [.. polyline.Points],
        ArcPrimitive arc => [At(arc, 0), At(arc, 1), At(arc, 0.5)],
        _ => [],
    };

    /// <summary>
    /// The shape with grip <paramref name="index"/> dragged to <paramref name="to"/>: a corner moves with the opposite one fixed, an end or a
    /// point moves alone, an arc passes through its two ends and its middle grip. Null when that would leave nothing to see (no width or no
    /// height, an arc whose three points are on one line).
    /// </summary>
    public static Primitive? Moved(Primitive primitive, int index, Point2 to)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        var points = Points(primitive);
        if (index < 0 || index >= points.Count)
        {
            return null;
        }

        switch (primitive)
        {
            case LinePrimitive line:
                var moved = index == 0 ? line with { From = to } : line with { To = to };
                return moved.From == moved.To ? null : moved;
            case PolylinePrimitive polyline:
                return polyline with { Points = ValueList.From(polyline.Points.Select((p, i) => i == index ? to : p)) };
            case ArcPrimitive:
                var through = points.Select((p, i) => i == index ? to : p).ToList();
                return PrimitiveGeometry.ArcThrough(through[0], through[1], through[2]);
        }

        var fixedCorner = points[(index + 2) % 4];
        var (width, height) = (Math.Abs(to.X - fixedCorner.X), Math.Abs(to.Y - fixedCorner.Y));
        if (width < 1e-6 || height < 1e-6)
        {
            return null;
        }

        var centre = new Point2((to.X + fixedCorner.X) / 2, (to.Y + fixedCorner.Y) / 2);
        return primitive switch
        {
            RectanglePrimitive rect => rect with { Corner1 = fixedCorner, Corner2 = to },
            EllipsePrimitive ellipse => ellipse with { Center = centre, RadiusX = width / 2, RadiusY = height / 2 },
            CirclePrimitive circle => circle with { Center = centre, Radius = Math.Max(width, height) / 2 },
            _ => null,
        };
    }

    /// <summary>The outline of a primitive as a polyline (closed shapes end where they start), for a drag's preview and for picking an
    /// unfilled shape by its edge; empty for a text or a path.</summary>
    public static IReadOnlyList<Point2> Outline(Primitive primitive)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        switch (primitive)
        {
            case LinePrimitive line:
                return [line.From, line.To];
            case RectanglePrimitive rect:
                var corners = Corners(rect.Corner1, rect.Corner2);
                return [.. corners, corners[0]];
            case PolylinePrimitive polyline:
                return polyline.Closed && polyline.Points.Count > 2 ? [.. polyline.Points, polyline.Points[0]] : [.. polyline.Points];
            case EllipsePrimitive ellipse:
                return DrawTools.Ring(ellipse.Center, ellipse.RadiusX, ellipse.RadiusY);
            case CirclePrimitive circle:
                return DrawTools.Ring(circle.Center, circle.Radius, circle.Radius);
            case ArcPrimitive arc:
                return DrawTools.Ring(arc.Center, arc.Radius, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg);
            default:
                return [];
        }
    }

    /// <summary>The four corners of the box through two opposite ones, round the box: so corner i is opposite corner i + 2.</summary>
    private static IReadOnlyList<Point2> Corners(Point2 a, Point2 b)
    {
        var (minX, maxX, minY, maxY) = (Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y));
        return [new Point2(minX, minY), new Point2(maxX, minY), new Point2(maxX, maxY), new Point2(minX, maxY)];
    }

    /// <summary>The point of an arc a fraction of the way along it (0 its start, 1 its end).</summary>
    private static Point2 At(ArcPrimitive arc, double along)
    {
        var radians = (arc.StartAngleDeg + (arc.SweepAngleDeg * along)) * Math.PI / 180;
        return new Point2(arc.Center.X + (arc.Radius * Math.Cos(radians)), arc.Center.Y + (arc.Radius * Math.Sin(radians)));
    }
}
