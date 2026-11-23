// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>A grip of a selected page shape: a corner of a rectangle or of an ellipse's box, an end of a line, a point of a polyline.</summary>
public readonly record struct ShapeHandle(SheetGraphicRenderItem Shape, int Index, Point2 Position);

/// <summary>
/// CR-32: where the grips of a selected line, rectangle, ellipse or polyline are, what dragging one makes of the shape, and
/// where its outline runs (a click picks an unfilled shape on its outline only, so a frame drawn round a group does not catch
/// every click inside it). The renderer draws the grips, the select tool picks and drags them.
/// </summary>
public static class ShapeHandles
{
    private const double ReachPixels = 6;
    private const int EllipseSteps = 48;

    /// <summary>The grips of <paramref name="shape"/>; none for a shape with no editable points (an image, a path, a text).</summary>
    public static IEnumerable<ShapeHandle> Of(SheetGraphicRenderItem shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return Points(shape.Graphic.Primitive).Select((p, i) => new ShapeHandle(shape, i, p));
    }

    /// <summary>The grip points of a primitive, in order (see <see cref="Moved"/>).</summary>
    public static IReadOnlyList<Point2> Points(Primitive primitive) => primitive switch
    {
        LinePrimitive line => [line.From, line.To],
        RectanglePrimitive rect => Corners(rect.Corner1, rect.Corner2),
        EllipsePrimitive ellipse => Corners(new Point2(ellipse.Center.X - ellipse.RadiusX, ellipse.Center.Y - ellipse.RadiusY), new Point2(ellipse.Center.X + ellipse.RadiusX, ellipse.Center.Y + ellipse.RadiusY)),
        CirclePrimitive circle => Corners(new Point2(circle.Center.X - circle.Radius, circle.Center.Y - circle.Radius), new Point2(circle.Center.X + circle.Radius, circle.Center.Y + circle.Radius)),
        PolylinePrimitive polyline => [.. polyline.Points],
        _ => [],
    };

    /// <summary>The shape with grip <paramref name="index"/> dragged to <paramref name="to"/>: a corner moves with the opposite
    /// one fixed, an end or a point moves alone. Null when that would leave nothing to see (no width or no height).</summary>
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

    /// <summary>The outline of a primitive as a polyline (closed shapes end where they start), for a drag's preview and for
    /// picking an unfilled shape by its edge.</summary>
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
                return Ellipse(ellipse.Center, ellipse.RadiusX, ellipse.RadiusY);
            case CirclePrimitive circle:
                return Ellipse(circle.Center, circle.Radius, circle.Radius);
            default:
                return [];
        }
    }

    /// <summary>The shape is picked anywhere inside its box (filled, or with no outline to aim at), not only on its edge.</summary>
    public static bool IsPickedInside(SheetGraphicRenderItem shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return shape.Graphic.Primitive.Style?.Fill is not null || Outline(shape.Graphic.Primitive).Count < 2;
    }

    /// <summary>The outline of <paramref name="shape"/> passes within <paramref name="radius"/> of <paramref name="point"/>.</summary>
    public static bool IsNearOutline(SheetGraphicRenderItem shape, Point2 point, double radius)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var outline = Outline(shape.Graphic.Primitive);
        for (var i = 0; i + 1 < outline.Count; i++)
        {
            var on = Tools.WireHitTest.ClosestPointOnSegment(point, outline[i], outline[i + 1]);
            var (dx, dy) = (point.X - on.X, point.Y - on.Y);
            if ((dx * dx) + (dy * dy) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The selected page shapes drawn in <paramref name="scene"/>.</summary>
    public static IEnumerable<SheetGraphicRenderItem> SelectedShapes(Scene scene, IEnumerable<EntityRef> selected)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(selected);
        return selected.Where(s => s.Kind == EntityKind.SheetGraphic).SelectMany(scene.ItemsOf).OfType<SheetGraphicRenderItem>();
    }

    /// <summary>The nearest grip of a selected shape within reach of <paramref name="point"/>.</summary>
    public static ShapeHandle? At(Scene scene, IEnumerable<EntityRef> selected, Point2 point, double zoom)
    {
        var reach = ReachPixels / zoom;
        ShapeHandle? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var handle in SelectedShapes(scene, selected).SelectMany(Of))
        {
            var (dx, dy) = (handle.Position.X - point.X, handle.Position.Y - point.Y);
            var distance = (dx * dx) + (dy * dy);
            if (distance <= reach * reach && distance < nearestDistance)
            {
                nearest = handle;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>The four corners of the box through two opposite ones, round the box: so corner i is opposite corner i + 2.</summary>
    private static IReadOnlyList<Point2> Corners(Point2 a, Point2 b)
    {
        var (minX, maxX, minY, maxY) = (Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y));
        return [new Point2(minX, minY), new Point2(maxX, minY), new Point2(maxX, maxY), new Point2(minX, maxY)];
    }

    private static IReadOnlyList<Point2> Ellipse(Point2 centre, double rx, double ry) =>
        [.. Enumerable.Range(0, EllipseSteps + 1).Select(i => i * 2 * Math.PI / EllipseSteps).Select(a => new Point2(centre.X + (rx * Math.Cos(a)), centre.Y + (ry * Math.Sin(a))))];
}
