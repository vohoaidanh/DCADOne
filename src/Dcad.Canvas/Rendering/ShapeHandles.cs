// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;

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

    /// <summary>The grips of <paramref name="shape"/>; none for a shape with no editable points (an image, a path, a text).</summary>
    public static IEnumerable<ShapeHandle> Of(SheetGraphicRenderItem shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return Points(shape.Graphic.Primitive).Select((p, i) => new ShapeHandle(shape, i, p));
    }

    /// <summary>The grip points of a primitive, in order (see <see cref="Moved"/>): the drawing kit's <see cref="PrimitiveGrips"/>.</summary>
    public static IReadOnlyList<Point2> Points(Primitive primitive) => PrimitiveGrips.Points(primitive);

    /// <summary>The shape with grip <paramref name="index"/> dragged to <paramref name="to"/> (<see cref="PrimitiveGrips.Moved"/>).</summary>
    public static Primitive? Moved(Primitive primitive, int index, Point2 to) => PrimitiveGrips.Moved(primitive, index, to);

    /// <summary>The outline of a primitive as a polyline (<see cref="PrimitiveGrips.Outline"/>).</summary>
    public static IReadOnlyList<Point2> Outline(Primitive primitive) => PrimitiveGrips.Outline(primitive);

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
}
