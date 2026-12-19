// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Routing;

/// <summary>
/// The automatic path of a wire (WR-02): horizontal and vertical segments from one end to the other, leaving each along
/// its direction for at least a stub, with the fewest bends. A pure function, so the screen and the PDF draw the same path.
/// The rules and their numbers are in docs/ui/schematic/items/routing.md.
/// </summary>
public static class WireRouter
{
    /// <summary>The shortest run straight out of an end: one step of the pin grid.</summary>
    public const double StubMm = 2.5;

    private const double GridMm = 2.5;
    private const double Epsilon = 1e-6;
    private const int MaxPoints = 6; // an end, a stub, two corners, a stub, an end
    private const int CandidateCount = 9;

    /// <summary>The path from <paramref name="from"/> to <paramref name="to"/>, both ends included.</summary>
    /// <param name="from">The first end.</param>
    /// <param name="leaving">The way the wire leaves the first end.</param>
    /// <param name="to">The second end.</param>
    /// <param name="leavingTo">The way the wire would leave the second end, so it arrives against this.</param>
    public static IReadOnlyList<Point2> Route(Point2 from, Direction leaving, Point2 to, Direction leavingTo)
    {
        var (out1, out2) = (Vector(leaving), Vector(leavingTo));
        if (Facing(from, out1, to, out2))
        {
            return [from, to];
        }

        var a = new Point2(from.X + (out1.X * StubMm), from.Y + (out1.Y * StubMm));
        var b = new Point2(to.X + (out2.X * StubMm), to.Y + (out2.Y * StubMm));
        var (midX, midY) = (Middle(a.X, b.X), Middle(a.Y, b.Y));
        var (lowX, highX) = (Math.Min(a.X, b.X) - StubMm, Math.Max(a.X, b.X) + StubMm);
        var (lowY, highY) = (Math.Min(a.Y, b.Y) - StubMm, Math.Max(a.Y, b.Y) + StubMm);

        // In order of preference among paths with as many bends and as long: the centred one first (a symmetric Z), then those
        // hugging an end, then those going around. A pin that leaves sideways tries the sideways form first.
        Span<Point2> candidates = stackalloc Point2[CandidateCount * 2];
        Span<int> corners = stackalloc int[CandidateCount];
        var count = 0;
        corners[count++] = 0;
        if (out1.X != 0)
        {
            Across(candidates, corners, ref count, midX, a, b);
            Along(candidates, corners, ref count, midY, a, b);
        }
        else
        {
            Along(candidates, corners, ref count, midY, a, b);
            Across(candidates, corners, ref count, midX, a, b);
        }

        candidates[2 * count] = new Point2(b.X, a.Y);
        corners[count++] = 1;
        candidates[2 * count] = new Point2(a.X, b.Y);
        corners[count++] = 1;
        Across(candidates, corners, ref count, lowX, a, b);
        Across(candidates, corners, ref count, highX, a, b);
        Along(candidates, corners, ref count, lowY, a, b);
        Along(candidates, corners, ref count, highY, a, b);

        Span<Point2> path = stackalloc Point2[MaxPoints];
        Span<Point2> best = stackalloc Point2[MaxPoints];
        var bestCount = 0;
        var bestBends = int.MaxValue;
        var bestLength = double.PositiveInfinity;
        for (var i = 0; i < count; i++)
        {
            var points = Build(path, from, a, corners[i], candidates[2 * i], candidates[(2 * i) + 1], b, to);
            if (points - 2 > bestBends || !IsValid(path[..points], out1, out2))
            {
                continue;
            }

            var length = Length(path[..points]);
            var bends = points - 2;
            if (bends < bestBends || (bends == bestBends && length < bestLength - Epsilon))
            {
                (bestBends, bestLength, bestCount) = (bends, length, points);
                path[..points].CopyTo(best);
            }
        }

        if (bestCount == 0)
        {
            // Ends too close for their stubs, or on top of each other: one bend on the grid rather than a knot, never an error.
            return Same(from.X, to.X) || Same(from.Y, to.Y) ? [from, to] : [from, new Point2(to.X, from.Y), to];
        }

        return best[..bestCount].ToArray();
    }

    private static void Across(Span<Point2> candidates, Span<int> corners, ref int count, double x, Point2 a, Point2 b)
    {
        candidates[2 * count] = new Point2(x, a.Y);
        candidates[(2 * count) + 1] = new Point2(x, b.Y);
        corners[count++] = 2;
    }

    private static void Along(Span<Point2> candidates, Span<int> corners, ref int count, double y, Point2 a, Point2 b)
    {
        candidates[2 * count] = new Point2(a.X, y);
        candidates[(2 * count) + 1] = new Point2(b.X, y);
        corners[count++] = 2;
    }

    /// <summary>The way out of a pin that a point at <paramref name="other"/> would use: back toward it, on the longer axis.</summary>
    public static Direction Toward(Point2 from, Point2 other)
    {
        var (dx, dy) = (other.X - from.X, other.Y - from.Y);
        return Math.Abs(dx) >= Math.Abs(dy)
            ? dx >= 0 ? Direction.Right : Direction.Left
            : dy >= 0 ? Direction.Up : Direction.Down;
    }

    public static Point2 Vector(Direction direction) => direction switch
    {
        Direction.Left => new Point2(-1, 0),
        Direction.Right => new Point2(1, 0),
        Direction.Up => new Point2(0, 1),
        _ => new Point2(0, -1),
    };

    public static Direction Opposite(Direction direction) => direction switch
    {
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        Direction.Up => Direction.Down,
        _ => Direction.Up,
    };

    /// <summary>Two ends looking at each other on one line take the straight line, however close they are.</summary>
    private static bool Facing(Point2 from, Point2 out1, Point2 to, Point2 out2)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        return out1.X == -out2.X && out1.Y == -out2.Y
            && Math.Abs((dx * out1.Y) - (dy * out1.X)) < Epsilon
            && (dx * out1.X) + (dy * out1.Y) >= -Epsilon;
    }

    /// <summary>The middle, on the grid: an equal path never depends on which end was drawn first by more than a step.</summary>
    private static double Middle(double a, double b) => Math.Floor(((a + b) / 2 / GridMm) + 0.5) * GridMm;

    /// <summary>Writes the path without repeated points or points in the middle of a straight run; returns how many.</summary>
    private static int Build(Span<Point2> path, Point2 from, Point2 a, int corners, Point2 c1, Point2 c2, Point2 b, Point2 to)
    {
        var count = 0;
        Add(path, ref count, from);
        Add(path, ref count, a);
        if (corners >= 1)
        {
            Add(path, ref count, c1);
        }

        if (corners >= 2)
        {
            Add(path, ref count, c2);
        }

        Add(path, ref count, b);
        Add(path, ref count, to);
        return count;
    }

    private static void Add(Span<Point2> path, ref int count, Point2 point)
    {
        if (count > 0 && Same(path[count - 1], point))
        {
            return;
        }

        // A point straight on from the last two replaces the last; one straight back is left, for IsValid to refuse.
        if (count > 1 && Dot(path[count - 2], path[count - 1], point) > 0)
        {
            path[count - 1] = point;
            return;
        }

        path[count++] = point;
    }

    /// <summary>The cosine's sign of the turn at <paramref name="q"/>: 1 straight on, -1 straight back, 0 for a bend or a slant.</summary>
    private static int Dot(Point2 p, Point2 q, Point2 r)
    {
        var (ux, uy, vx, vy) = (q.X - p.X, q.Y - p.Y, r.X - q.X, r.Y - q.Y);
        if (Math.Abs((ux * vy) - (uy * vx)) > Epsilon)
        {
            return 0;
        }

        return Math.Sign((ux * vx) + (uy * vy));
    }

    /// <summary>Whether a path keeps the rules between its ends: it leaves and arrives by a stub, never goes back on itself and never meets itself.</summary>
    internal static bool IsValid(ReadOnlySpan<Point2> path, Direction leaving, Direction leavingTo) => IsValid(path, Vector(leaving), Vector(leavingTo));

    private static bool IsValid(ReadOnlySpan<Point2> path, Point2 out1, Point2 out2)
    {
        if (path.Length < 2)
        {
            return false;
        }

        // Leaves along its direction and arrives against the other's.
        if (!Along(path[0], path[1], out1) || !Along(path[^1], path[^2], out2))
        {
            return false;
        }

        for (var i = 0; i + 2 < path.Length; i++)
        {
            if (Dot(path[i], path[i + 1], path[i + 2]) < 0)
            {
                return false;
            }
        }

        for (var i = 0; i + 1 < path.Length; i++)
        {
            var isOrthogonal = Math.Abs(path[i].X - path[i + 1].X) < Epsilon || Math.Abs(path[i].Y - path[i + 1].Y) < Epsilon;
            if (!isOrthogonal)
            {
                return false;
            }

            for (var j = i + 2; j + 1 < path.Length; j++)
            {
                if (Touch(path[i], path[i + 1], path[j], path[j + 1]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool Along(Point2 from, Point2 to, Point2 direction)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        return Math.Abs((dx * direction.Y) - (dy * direction.X)) < Epsilon && (dx * direction.X) + (dy * direction.Y) >= StubMm - Epsilon;
    }

    private static bool Touch(Point2 a1, Point2 a2, Point2 b1, Point2 b2) =>
        Math.Max(Math.Min(a1.X, a2.X), Math.Min(b1.X, b2.X)) <= Math.Min(Math.Max(a1.X, a2.X), Math.Max(b1.X, b2.X)) + Epsilon
        && Math.Max(Math.Min(a1.Y, a2.Y), Math.Min(b1.Y, b2.Y)) <= Math.Min(Math.Max(a1.Y, a2.Y), Math.Max(b1.Y, b2.Y)) + Epsilon;

    private static double Length(ReadOnlySpan<Point2> path)
    {
        var length = 0.0;
        for (var i = 0; i + 1 < path.Length; i++)
        {
            length += Math.Abs(path[i + 1].X - path[i].X) + Math.Abs(path[i + 1].Y - path[i].Y);
        }

        return length;
    }

    private static bool Same(Point2 a, Point2 b) => Same(a.X, b.X) && Same(a.Y, b.Y);

    private static bool Same(double a, double b) => Math.Abs(a - b) < Epsilon;
}
