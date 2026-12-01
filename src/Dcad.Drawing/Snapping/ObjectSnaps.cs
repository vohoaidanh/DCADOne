// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>What an object snap point is, strongest first: when two lie on the same spot the stronger one names it.</summary>
public enum ObjectSnapKind
{
    /// <summary>An end or a corner of a shape, a polyline's point, a text's insertion point.</summary>
    End,

    /// <summary>Where two straight edges cross.</summary>
    Intersection,

    /// <summary>The middle of a straight edge or of an arc.</summary>
    Middle,

    /// <summary>The centre of a circle, an ellipse, an arc or a rectangle.</summary>
    Centre,

    /// <summary>A point the host gives (the corner or edge of its paper, a drawing area, a title block).</summary>
    Border,
}

public readonly record struct ObjectSnapPoint(Point2 At, ObjectSnapKind Kind);

/// <summary>
/// CR-35 step 6 / ADR 0022: the object snaps of free drawing - the ends, middles and centres of shapes and the crossings of their
/// straight edges. Pure: a host's drawing gives the shapes near the pointer, the controller asks for the nearest point within the pick
/// tolerance and uses it in place of the grid. Curves give their ends, middle and centre, not their crossings (an approximation would
/// put a point off the curve).
/// </summary>
public static class ObjectSnaps
{
    /// <summary>Two points closer than this are one spot (for a tie between kinds).</summary>
    private const double Same = 1e-9;

    /// <summary>The snap points of one shape (no crossings: those need two).</summary>
    public static IReadOnlyList<ObjectSnapPoint> Of(Primitive shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var points = new List<ObjectSnapPoint>();
        switch (shape)
        {
            case LinePrimitive line:
                points.Add(new(line.From, ObjectSnapKind.End));
                points.Add(new(line.To, ObjectSnapKind.End));
                points.Add(new(Mid(line.From, line.To), ObjectSnapKind.Middle));
                break;
            case RectanglePrimitive rect:
                Corners(PrimitiveGrips.Outline(rect), points, closed: true);
                points.Add(new(Mid(rect.Corner1, rect.Corner2), ObjectSnapKind.Centre));
                break;
            case PolylinePrimitive polyline:
                Corners(PrimitiveGrips.Outline(polyline), points, polyline.Closed && polyline.Points.Count > 2);
                break;
            case CirclePrimitive circle:
                points.Add(new(circle.Center, ObjectSnapKind.Centre));
                break;
            case EllipsePrimitive ellipse:
                points.Add(new(ellipse.Center, ObjectSnapKind.Centre));
                break;
            case ArcPrimitive arc:
                var grips = PrimitiveGrips.Points(arc); // start, end, middle of the curve
                points.Add(new(grips[0], ObjectSnapKind.End));
                points.Add(new(grips[1], ObjectSnapKind.End));
                points.Add(new(grips[2], ObjectSnapKind.Middle));
                points.Add(new(arc.Center, ObjectSnapKind.Centre));
                break;
            case TextPrimitive text:
                points.Add(new(text.Position, ObjectSnapKind.End));
                break;
        }

        return points;
    }

    /// <summary>
    /// The snap point nearest to <paramref name="at"/> within <paramref name="tolerance"/> among <paramref name="shapes"/> (their own points
    /// and the crossings of their straight edges) and the host's <paramref name="extra"/> points; null when none is that near. On a tie the
    /// stronger kind wins (<see cref="ObjectSnapKind"/> order).
    /// </summary>
    public static ObjectSnapPoint? Nearest(IEnumerable<Primitive> shapes, IEnumerable<ObjectSnapPoint> extra, Point2 at, double tolerance)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(extra);
        ObjectSnapPoint? best = null;
        var bestDistance = double.MaxValue;

        void Consider(ObjectSnapPoint candidate)
        {
            var distance = DrawTools.Distance(candidate.At, at);
            if (distance > tolerance)
            {
                return;
            }

            if (best is not { } current || distance < bestDistance - Same || (distance <= bestDistance + Same && candidate.Kind < current.Kind))
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        var edges = new List<(Point2 A, Point2 B)>();
        foreach (var shape in shapes)
        {
            foreach (var point in Of(shape))
            {
                Consider(point);
            }

            edges.AddRange(StraightEdges(shape).Where(e => DistanceToSegment(at, e.A, e.B) <= tolerance));
        }

        foreach (var point in extra)
        {
            Consider(point);
        }

        for (var i = 0; i < edges.Count; i++)
        {
            for (var j = i + 1; j < edges.Count; j++)
            {
                if (Cross(edges[i], edges[j]) is { } crossing)
                {
                    Consider(new(crossing, ObjectSnapKind.Intersection));
                }
            }
        }

        return best;
    }

    /// <summary>The corners and edge middles of a box as <see cref="ObjectSnapKind.Border"/> points (a host's paper, drawing area).</summary>
    public static IEnumerable<ObjectSnapPoint> Border(Rect2 box)
    {
        var (midX, midY) = ((box.MinX + box.MaxX) / 2, (box.MinY + box.MaxY) / 2);
        Point2[] points =
        [
            new(box.MinX, box.MinY), new(box.MaxX, box.MinY), new(box.MaxX, box.MaxY), new(box.MinX, box.MaxY),
            new(midX, box.MinY), new(box.MaxX, midY), new(midX, box.MaxY), new(box.MinX, midY),
        ];
        return points.Select(p => new ObjectSnapPoint(p, ObjectSnapKind.Border));
    }

    private static Point2 Mid(Point2 a, Point2 b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);

    /// <summary>The corners of an outline as ends, the middles of its edges as middles (an outline that is closed repeats its start).</summary>
    private static void Corners(IReadOnlyList<Point2> outline, List<ObjectSnapPoint> points, bool closed)
    {
        var count = closed ? outline.Count - 1 : outline.Count;
        for (var i = 0; i < count; i++)
        {
            points.Add(new(outline[i], ObjectSnapKind.End));
        }

        for (var i = 0; i + 1 < outline.Count; i++)
        {
            points.Add(new(Mid(outline[i], outline[i + 1]), ObjectSnapKind.Middle));
        }
    }

    private static IEnumerable<(Point2 A, Point2 B)> StraightEdges(Primitive shape)
    {
        if (shape is not (LinePrimitive or RectanglePrimitive or PolylinePrimitive))
        {
            yield break;
        }

        var outline = PrimitiveGrips.Outline(shape);
        for (var i = 0; i + 1 < outline.Count; i++)
        {
            yield return (outline[i], outline[i + 1]);
        }
    }

    /// <summary>Where two segments cross (ends included), or null when they do not or are parallel.</summary>
    private static Point2? Cross((Point2 A, Point2 B) p, (Point2 A, Point2 B) q)
    {
        var r = p.B - p.A;
        var s = q.B - q.A;
        var denominator = (r.X * s.Y) - (r.Y * s.X);
        if (Math.Abs(denominator) < 1e-12)
        {
            return null;
        }

        var qp = q.A - p.A;
        var t = ((qp.X * s.Y) - (qp.Y * s.X)) / denominator;
        var u = ((qp.X * r.Y) - (qp.Y * r.X)) / denominator;
        const double Slack = 1e-9;
        return t is >= -Slack and <= 1 + Slack && u is >= -Slack and <= 1 + Slack ? new Point2(p.A.X + (t * r.X), p.A.Y + (t * r.Y)) : null;
    }

    private static double DistanceToSegment(Point2 at, Point2 a, Point2 b)
    {
        var d = b - a;
        var lengthSquared = (d.X * d.X) + (d.Y * d.Y);
        if (lengthSquared == 0)
        {
            return DrawTools.Distance(at, a);
        }

        var t = Math.Clamp((((at.X - a.X) * d.X) + ((at.Y - a.Y) * d.Y)) / lengthSquared, 0, 1);
        return DrawTools.Distance(at, new Point2(a.X + (t * d.X), a.Y + (t * d.Y)));
    }
}
