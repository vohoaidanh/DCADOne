// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// ADR 0022 / CR-35: a plot frame's elements as the drawing kit sees them, and back. The frame keeps its own elements (pen, colour role,
/// <c>{expressions}</c>, anchor - what the kit never knows); the kit picks and moves a shape, and the shape it gives back is mapped
/// onto the element, keeping all the rest. A new element kind adds a case to each of the three functions (CR-35 step 6 added the
/// polyline, the circle and the arc).
/// </summary>
public static class FrameShapes
{
    /// <summary>The shape the kit picks the element by; null for a kind with no shape yet (it is then only shown).</summary>
    public static Primitive? Of(FrameElement element) => element switch
    {
        LineElement l => new LinePrimitive(new Point2(l.X1, l.Y1), new Point2(l.X2, l.Y2)),
        RectangleElement r => new RectanglePrimitive(new Point2(r.X, r.Y), new Point2(r.X + r.Width, r.Y + r.Height)),
        TextElement t => new TextPrimitive(BoxCorner(t), t.Text, t.HeightMm),
        PolylineElement p => new PolylinePrimitive(p.Points, p.Closed),
        CircleElement c => new CirclePrimitive(new Point2(c.X, c.Y), c.Radius),
        ArcElement a => new ArcPrimitive(new Point2(a.X, a.Y), a.Radius, a.StartDeg, a.SweepDeg),
        _ => null,
    };

    /// <summary>The element changed to the place and size of <paramref name="shape"/> (a move, a turn, a mirror); all else stays.</summary>
    public static FrameElement Reshape(FrameElement element, Primitive shape) => (element, shape) switch
    {
        (LineElement l, LinePrimitive p) => l with { X1 = p.From.X, Y1 = p.From.Y, X2 = p.To.X, Y2 = p.To.Y },
        (RectangleElement r, RectanglePrimitive p) => r with
        {
            X = Math.Min(p.Corner1.X, p.Corner2.X),
            Y = Math.Min(p.Corner1.Y, p.Corner2.Y),
            Width = Math.Abs(p.Corner2.X - p.Corner1.X),
            Height = Math.Abs(p.Corner2.Y - p.Corner1.Y),
        },
        (TextElement t, TextPrimitive p) => t with { X = t.X + (p.Position.X - BoxCorner(t).X), Y = t.Y + (p.Position.Y - BoxCorner(t).Y) },
        (PolylineElement l, PolylinePrimitive p) => l with { Points = p.Points, Closed = p.Closed },
        (CircleElement c, CirclePrimitive p) => c with { X = p.Center.X, Y = p.Center.Y, Radius = p.Radius },
        (ArcElement a, ArcPrimitive p) => a with { X = p.Center.X, Y = p.Center.Y, Radius = p.Radius, StartDeg = p.StartAngleDeg, SweepDeg = p.SweepAngleDeg },
        _ => element,
    };

    /// <summary>The element moved by an offset.</summary>
    public static FrameElement Move(FrameElement element, Point2 by) =>
        Of(element) is { } shape ? Reshape(element, PrimitiveGeometry.Move(shape, by)) : element;

    /// <summary>A new element for a shape a tool drew; null for a shape the frame has no element for.</summary>
    public static FrameElement? Make(Primitive shape, string id) => shape switch
    {
        LinePrimitive p => new LineElement { Id = id, X1 = p.From.X, Y1 = p.From.Y, X2 = p.To.X, Y2 = p.To.Y },
        RectanglePrimitive p => Reshape(new RectangleElement { Id = id, X = 0, Y = 0, Width = 0, Height = 0 }, p),
        TextPrimitive p => new TextElement { Id = id, X = p.Position.X, Y = p.Position.Y, Text = p.Text, HeightMm = p.HeightMm, Anchor = TextAnchor.BottomLeft },
        PolylinePrimitive p => new PolylineElement { Id = id, Points = p.Points, Closed = p.Closed },
        CirclePrimitive p => new CircleElement { Id = id, X = p.Center.X, Y = p.Center.Y, Radius = p.Radius },
        ArcPrimitive p => new ArcElement { Id = id, X = p.Center.X, Y = p.Center.Y, Radius = p.Radius, StartDeg = p.StartAngleDeg, SweepDeg = p.SweepAngleDeg },
        _ => null,
    };

    /// <summary>
    /// The lower left corner of a text's box (the kit's text shape starts there): the anchor point less the part of the box on its left and
    /// below it. The width is the kit's estimate of a text, so a press on the letters picks it.
    /// </summary>
    public static Point2 BoxCorner(TextElement text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var width = text.HeightMm * Math.Max(1, text.Text.Length) * 0.6;
        var (left, below) = text.Anchor switch
        {
            TextAnchor.TopLeft => (0.0, 1.0),
            TextAnchor.TopCenter => (0.5, 1.0),
            TextAnchor.TopRight => (1.0, 1.0),
            TextAnchor.MiddleLeft => (0.0, 0.5),
            TextAnchor.Center => (0.5, 0.5),
            TextAnchor.MiddleRight => (1.0, 0.5),
            TextAnchor.BottomLeft => (0.0, 0.0),
            TextAnchor.BottomCenter => (0.5, 0.0),
            _ => (1.0, 0.0),
        };
        return new Point2(text.X - (width * left), text.Y - (text.HeightMm * below));
    }
}
