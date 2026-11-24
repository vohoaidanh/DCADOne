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

    private static double Normal(double degrees) => ((degrees % 360) + 360) % 360;
}
