// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>How a primitive, a point and a direction move, turn and mirror (plain geometry; Y up, as a page).</summary>
public static class PrimitiveGeometry
{
    public static Point2 Turn(Point2 p, Point2 about) => (p - about).Rotate(Rotation.R90) + about;

    public static Point2 Mirror(Point2 p, double aboutX) => new((2 * aboutX) - p.X, p.Y);

    public static Direction Turn(Direction d) => d switch
    {
        Direction.Right => Direction.Up,
        Direction.Up => Direction.Left,
        Direction.Left => Direction.Down,
        _ => Direction.Right,
    };

    public static Direction Mirror(Direction d) => d switch
    {
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => d,
    };

    /// <summary>The primitive with every point mapped (a path through <see cref="PathGeometry"/>, its arcs as a move
    /// keeps them: use <see cref="Turn(Primitive, Point2)"/> and <see cref="Mirror(Primitive, double)"/> to turn or mirror).</summary>
    public static Primitive Map(Primitive primitive, Func<Point2, Point2> map) => primitive switch
    {
        LinePrimitive l => l with { From = map(l.From), To = map(l.To) },
        RectanglePrimitive r => r with { Corner1 = map(r.Corner1), Corner2 = map(r.Corner2) },
        PolylinePrimitive p => p with { Points = [.. p.Points.Select(map)] },
        CirclePrimitive c => c with { Center = map(c.Center) },
        ArcPrimitive a => a with { Center = map(a.Center) },
        EllipsePrimitive e => e with { Center = map(e.Center) },
        TextPrimitive t => t with { Position = map(t.Position) },
        PathPrimitive path => path with { Data = PathGeometry.Transform(path.Data, map) ?? path.Data },
        _ => primitive,
    };

    public static Primitive Move(Primitive primitive, Point2 by) => Map(primitive, p => p + by);

    /// <summary>A quarter turn counter-clockwise about <paramref name="about"/>.</summary>
    public static Primitive Turn(Primitive primitive, Point2 about)
    {
        if (primitive is PathPrimitive path)
        {
            return path with { Data = PathGeometry.Transform(path.Data, p => Turn(p, about), turnDeg: 90) ?? path.Data };
        }

        var moved = Map(primitive, p => Turn(p, about));
        return moved switch
        {
            ArcPrimitive a => a with { StartAngleDeg = Normal(a.StartAngleDeg + 90) },
            EllipsePrimitive e => e with { RadiusX = e.RadiusY, RadiusY = e.RadiusX },
            _ => moved,
        };
    }

    /// <summary>Mirrored left / right about the vertical line x = <paramref name="aboutX"/>.</summary>
    public static Primitive Mirror(Primitive primitive, double aboutX)
    {
        if (primitive is PathPrimitive path)
        {
            return path with { Data = PathGeometry.Transform(path.Data, p => Mirror(p, aboutX), flips: true) ?? path.Data };
        }

        var moved = Map(primitive, p => Mirror(p, aboutX));
        return moved is ArcPrimitive a ? a with { StartAngleDeg = Normal(180 - a.StartAngleDeg - a.SweepAngleDeg) } : moved;
    }

    /// <summary>The points a primitive spans (a circle's and an ellipse's extreme points, an arc's centre box).</summary>
    public static IEnumerable<Point2> PointsOf(Primitive primitive) => primitive switch
    {
        LinePrimitive l => [l.From, l.To],
        RectanglePrimitive r => [r.Corner1, r.Corner2],
        PolylinePrimitive p => p.Points,
        CirclePrimitive c => [c.Center + new Point2(-c.Radius, -c.Radius), c.Center + new Point2(c.Radius, c.Radius)],
        ArcPrimitive a => [a.Center + new Point2(-a.Radius, -a.Radius), a.Center + new Point2(a.Radius, a.Radius)],
        EllipsePrimitive e => [e.Center + new Point2(-e.RadiusX, -e.RadiusY), e.Center + new Point2(e.RadiusX, e.RadiusY)],
        TextPrimitive t => [t.Position],
        PathPrimitive path => PathGeometry.Sample(path.Data),
        _ => [],
    };

    /// <summary>The box a primitive spans, or null for one with no points.</summary>
    public static Rect2? Bounds(Primitive primitive)
    {
        var points = PointsOf(primitive).ToList();
        return points.Count == 0 ? null : new Rect2(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
    }

    /// <summary>How far <paramref name="at"/> is from what is drawn of <paramref name="primitive"/> (its outline; a text's box), in mm.</summary>
    public static double Distance(Primitive primitive, Point2 at) => primitive switch
    {
        LinePrimitive l => ToSegment(at, l.From, l.To),
        RectanglePrimitive r => ToOutline(at, [r.Corner1, new(r.Corner2.X, r.Corner1.Y), r.Corner2, new(r.Corner1.X, r.Corner2.Y)], closed: true),
        PolylinePrimitive p => p.Points.Count == 1 ? Length(at - p.Points[0]) : ToOutline(at, p.Points, p.Closed),
        CirclePrimitive c => Math.Abs(Length(at - c.Center) - c.Radius),
        ArcPrimitive a => ToOutline(at, DrawTools.Ring(a.Center, a.Radius, a.Radius, a.StartAngleDeg, a.SweepAngleDeg), closed: false),
        EllipsePrimitive e => ToOutline(at, DrawTools.Ring(e.Center, e.RadiusX, e.RadiusY), closed: true),
        PathPrimitive path => PathGeometry.Distance(path.Data, at),
        TextPrimitive t => ToBox(at, t.Position, t.HeightMm * Math.Max(1, t.Text.Length) * 0.6, t.HeightMm),
        _ => double.PositiveInfinity,
    };

    private static double Length(Point2 d) => Math.Sqrt((d.X * d.X) + (d.Y * d.Y));

    private static double ToSegment(Point2 p, Point2 a, Point2 b)
    {
        var ab = b - a;
        var lengthSquared = (ab.X * ab.X) + (ab.Y * ab.Y);
        if (lengthSquared == 0)
        {
            return Length(p - a);
        }

        var t = Math.Clamp((((p.X - a.X) * ab.X) + ((p.Y - a.Y) * ab.Y)) / lengthSquared, 0, 1);
        return Length(p - new Point2(a.X + (t * ab.X), a.Y + (t * ab.Y)));
    }

    private static double ToOutline(Point2 p, IReadOnlyList<Point2> points, bool closed)
    {
        var best = double.PositiveInfinity;
        for (var i = 1; i < points.Count; i++)
        {
            best = Math.Min(best, ToSegment(p, points[i - 1], points[i]));
        }

        return closed && points.Count > 2 ? Math.Min(best, ToSegment(p, points[^1], points[0])) : best;
    }

    /// <summary>Zero inside the box, else the distance to it (a text is picked anywhere on it).</summary>
    private static double ToBox(Point2 p, Point2 corner, double width, double height)
    {
        var dx = Math.Max(Math.Max(corner.X - p.X, 0), p.X - (corner.X + width));
        var dy = Math.Max(Math.Max(corner.Y - p.Y, 0), p.Y - (corner.Y + height));
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static double Normal(double degrees) => ((degrees % 360) + 360) % 360;

    /// <summary>The arc from <paramref name="start"/> to <paramref name="end"/> passing <paramref name="via"/>; null
    /// when the three points are on one line.</summary>
    public static ArcPrimitive? ArcThrough(Point2 start, Point2 end, Point2 via)
    {
        var d = 2 * ((start.X * (end.Y - via.Y)) + (end.X * (via.Y - start.Y)) + (via.X * (start.Y - end.Y)));
        if (Math.Abs(d) < 1e-9)
        {
            return null;
        }

        static double Sq(Point2 p) => (p.X * p.X) + (p.Y * p.Y);
        var cx = ((Sq(start) * (end.Y - via.Y)) + (Sq(end) * (via.Y - start.Y)) + (Sq(via) * (start.Y - end.Y))) / d;
        var cy = ((Sq(start) * (via.X - end.X)) + (Sq(end) * (start.X - via.X)) + (Sq(via) * (end.X - start.X))) / d;
        var center = new Point2(cx, cy);
        double Angle(Point2 p) => Math.Atan2(p.Y - cy, p.X - cx) * 180 / Math.PI;
        var a0 = Angle(start);
        var sweep = Normal(Angle(end) - a0);
        var viaSweep = Normal(Angle(via) - a0);
        if (viaSweep > sweep)
        {
            sweep -= 360; // the arc goes the other way round, through the third point
        }

        return new ArcPrimitive(center, DrawTools.Distance(center, start), Normal(a0), sweep);
    }
}
