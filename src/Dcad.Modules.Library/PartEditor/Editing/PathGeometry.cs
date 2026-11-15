// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>One segment of a path in absolute form: M, L, C (two controls then the end), Q (one control), A or Z.</summary>
public sealed record PathSegment(char Op, IReadOnlyList<Point2> Points)
{
    public double RadiusX { get; init; }

    public double RadiusY { get; init; }

    public double RotationDeg { get; init; }

    public bool LargeArc { get; init; }

    public bool Sweep { get; init; }

    /// <summary>The point the segment ends at (none for Z).</summary>
    public Point2? End => Points.Count > 0 ? Points[^1] : null;
}

/// <summary>
/// The geometry of a <c>PathPrimitive</c> in plain C# (no Skia): SVG path data read into absolute segments, mapped by
/// a move, a quarter turn, a mirror or a uniform scale, sampled for its box and hit test, and written back. What SVG
/// import makes, the drawing tools move, and a later curve tool or grip edits, all go through here.
/// </summary>
public static class PathGeometry
{
    /// <summary>The segments of <paramref name="data"/> (H / V become L, S / T become C / Q, relative becomes absolute);
    /// null when the data is not a path.</summary>
    public static IReadOnlyList<PathSegment>? Parse(string data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var tokens = Tokens(data);
        if (tokens is null)
        {
            return null;
        }

        var segments = new List<PathSegment>();
        var at = 0;
        var current = Point2.Origin;
        var start = Point2.Origin;
        Point2? lastCubic = null;
        Point2? lastQuad = null;
        var op = '\0';
        while (at < tokens.Count)
        {
            if (tokens[at] is char c)
            {
                op = c;
                at++;
            }
            else if (op == '\0')
            {
                return null;
            }

            var relative = char.IsLower(op);
            var upper = char.ToUpperInvariant(op);
            double Next()
            {
                if (at >= tokens.Count || tokens[at] is not double value)
                {
                    throw new FormatException();
                }

                at++;
                return value;
            }

            Point2 NextPoint()
            {
                var x = Next();
                var y = Next();
                return relative ? new Point2(current.X + x, current.Y + y) : new Point2(x, y);
            }

            try
            {
                switch (upper)
                {
                    case 'M':
                        current = NextPoint();
                        start = current;
                        segments.Add(new PathSegment('M', [current]));
                        op = relative ? 'l' : 'L'; // more pairs after a move are lines
                        lastCubic = lastQuad = null;
                        continue;
                    case 'L':
                        current = NextPoint();
                        segments.Add(new PathSegment('L', [current]));
                        break;
                    case 'H':
                        var x = Next();
                        current = new Point2(relative ? current.X + x : x, current.Y);
                        segments.Add(new PathSegment('L', [current]));
                        break;
                    case 'V':
                        var y = Next();
                        current = new Point2(current.X, relative ? current.Y + y : y);
                        segments.Add(new PathSegment('L', [current]));
                        break;
                    case 'C':
                    case 'S':
                        var c1 = upper == 'C' ? NextPoint() : lastCubic is { } lc ? current + (current - lc) : current;
                        var c2 = NextPoint();
                        var end = NextPoint();
                        segments.Add(new PathSegment('C', [c1, c2, end]));
                        current = end;
                        lastCubic = c2;
                        lastQuad = null;
                        continue;
                    case 'Q':
                    case 'T':
                        var q = upper == 'Q' ? NextPoint() : lastQuad is { } lq ? current + (current - lq) : current;
                        var qEnd = NextPoint();
                        segments.Add(new PathSegment('Q', [q, qEnd]));
                        current = qEnd;
                        lastQuad = q;
                        lastCubic = null;
                        continue;
                    case 'A':
                        var rx = Math.Abs(Next());
                        var ry = Math.Abs(Next());
                        var rotation = Next();
                        var large = Next() != 0;
                        var sweep = Next() != 0;
                        current = NextPoint();
                        segments.Add(new PathSegment('A', [current]) { RadiusX = rx, RadiusY = ry, RotationDeg = rotation, LargeArc = large, Sweep = sweep });
                        break;
                    case 'Z':
                        segments.Add(new PathSegment('Z', []));
                        current = start;
                        op = '\0';
                        break;
                    default:
                        return null;
                }
            }
            catch (FormatException)
            {
                return null;
            }

            lastCubic = lastQuad = null;
        }

        return segments.Count > 0 && segments[0].Op == 'M' ? segments : null;
    }

    /// <summary>The path written back, absolute, numbers rounded to 0.0001 mm.</summary>
    public static string Write(IEnumerable<PathSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var text = new StringBuilder();
        foreach (var s in segments)
        {
            if (text.Length > 0)
            {
                text.Append(' ');
            }

            text.Append(s.Op);
            if (s.Op == 'A')
            {
                text.Append(' ').Append(Number(s.RadiusX)).Append(' ').Append(Number(s.RadiusY)).Append(' ').Append(Number(s.RotationDeg))
                    .Append(s.LargeArc ? " 1" : " 0").Append(s.Sweep ? " 1" : " 0");
            }

            foreach (var p in s.Points)
            {
                text.Append(' ').Append(Number(p.X)).Append(' ').Append(Number(p.Y));
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// The path with every point mapped by <paramref name="map"/>, a similarity: <paramref name="scale"/> its uniform
    /// scale, <paramref name="turnDeg"/> its rotation and <paramref name="flips"/> whether it mirrors (an arc's radii,
    /// axis rotation and sweep follow). Null when the data is not a path.
    /// </summary>
    public static string? Transform(string data, Func<Point2, Point2> map, double scale = 1, double turnDeg = 0, bool flips = false)
    {
        ArgumentNullException.ThrowIfNull(map);
        return Parse(data) is not { } segments
            ? null
            : Write(segments.Select(s => s with
            {
                Points = [.. s.Points.Select(map)],
                RadiusX = s.RadiusX * scale,
                RadiusY = s.RadiusY * scale,
                RotationDeg = s.Op == 'A' ? Normal((flips ? -s.RotationDeg : s.RotationDeg) + turnDeg) : 0,
                Sweep = s.Op == 'A' && (flips ? !s.Sweep : s.Sweep),
            }));
    }

    /// <summary>Points along the path (curves and arcs sampled): its box and its hit test read them.</summary>
    public static IReadOnlyList<Point2> Sample(string data, int steps = 12)
    {
        if (Parse(data) is not { } segments)
        {
            return [];
        }

        var points = new List<Point2>();
        var current = Point2.Origin;
        var start = Point2.Origin;
        foreach (var s in segments)
        {
            switch (s.Op)
            {
                case 'M':
                    current = start = s.Points[0];
                    points.Add(current);
                    break;
                case 'L':
                    current = s.Points[0];
                    points.Add(current);
                    break;
                case 'C':
                    for (var i = 1; i <= steps; i++)
                    {
                        var t = (double)i / steps;
                        var u = 1 - t;
                        points.Add(Weigh((current, u * u * u), (s.Points[0], 3 * u * u * t), (s.Points[1], 3 * u * t * t), (s.Points[2], t * t * t)));
                    }

                    current = s.Points[2];
                    break;
                case 'Q':
                    for (var i = 1; i <= steps; i++)
                    {
                        var t = (double)i / steps;
                        var u = 1 - t;
                        points.Add(Weigh((current, u * u), (s.Points[0], 2 * u * t), (s.Points[1], t * t)));
                    }

                    current = s.Points[1];
                    break;
                case 'A':
                    points.AddRange(ArcPoints(current, s, steps));
                    current = s.Points[0];
                    break;
                case 'Z':
                    current = start;
                    points.Add(current);
                    break;
            }
        }

        return points;
    }

    /// <summary>The distance from <paramref name="at"/> to the sampled path (infinite for no path).</summary>
    public static double Distance(string data, Point2 at)
    {
        var points = Sample(data);
        var best = double.PositiveInfinity;
        for (var i = 1; i < points.Count; i++)
        {
            best = Math.Min(best, SegmentDistance(at, points[i - 1], points[i]));
        }

        return points.Count == 1 ? Length(at - points[0]) : best;
    }

    // SVG 1.1 F.6.5: the endpoint arc to its centre, then sampled.
    private static IEnumerable<Point2> ArcPoints(Point2 from, PathSegment arc, int steps)
    {
        var to = arc.Points[0];
        var (rx, ry) = (arc.RadiusX, arc.RadiusY);
        if (rx == 0 || ry == 0 || from == to)
        {
            yield return to;
            yield break;
        }

        var phi = arc.RotationDeg * Math.PI / 180;
        var (cos, sin) = (Math.Cos(phi), Math.Sin(phi));
        var dx = (from.X - to.X) / 2;
        var dy = (from.Y - to.Y) / 2;
        var x1 = (cos * dx) + (sin * dy);
        var y1 = (-sin * dx) + (cos * dy);
        var lambda = (x1 * x1 / (rx * rx)) + (y1 * y1 / (ry * ry));
        if (lambda > 1)
        {
            rx *= Math.Sqrt(lambda);
            ry *= Math.Sqrt(lambda);
        }

        var numerator = (rx * rx * ry * ry) - (rx * rx * y1 * y1) - (ry * ry * x1 * x1);
        var denominator = (rx * rx * y1 * y1) + (ry * ry * x1 * x1);
        var factor = Math.Sqrt(Math.Max(0, numerator / denominator)) * (arc.LargeArc == arc.Sweep ? -1 : 1);
        var cx1 = factor * rx * y1 / ry;
        var cy1 = -factor * ry * x1 / rx;
        var cx = (cos * cx1) - (sin * cy1) + ((from.X + to.X) / 2);
        var cy = (sin * cx1) + (cos * cy1) + ((from.Y + to.Y) / 2);
        var start = Math.Atan2((y1 - cy1) / ry, (x1 - cx1) / rx);
        var end = Math.Atan2((-y1 - cy1) / ry, (-x1 - cx1) / rx);
        var delta = end - start;
        if (arc.Sweep && delta < 0)
        {
            delta += 2 * Math.PI;
        }
        else if (!arc.Sweep && delta > 0)
        {
            delta -= 2 * Math.PI;
        }

        for (var i = 1; i <= steps; i++)
        {
            var angle = start + (delta * i / steps);
            var (ex, ey) = (rx * Math.Cos(angle), ry * Math.Sin(angle));
            yield return new Point2((cos * ex) - (sin * ey) + cx, (sin * ex) + (cos * ey) + cy);
        }
    }

    private static Point2 Weigh(params (Point2 P, double W)[] terms) =>
        new(terms.Sum(t => t.P.X * t.W), terms.Sum(t => t.P.Y * t.W));

    private static double SegmentDistance(Point2 p, Point2 a, Point2 b)
    {
        var ab = b - a;
        var lengthSquared = (ab.X * ab.X) + (ab.Y * ab.Y);
        var t = lengthSquared == 0 ? 0 : Math.Clamp((((p.X - a.X) * ab.X) + ((p.Y - a.Y) * ab.Y)) / lengthSquared, 0, 1);
        return Length(p - new Point2(a.X + (ab.X * t), a.Y + (ab.Y * t)));
    }

    private static double Length(Point2 v) => Math.Sqrt((v.X * v.X) + (v.Y * v.Y));

    private static double Normal(double degrees) => ((degrees % 360) + 360) % 360;

    private static string Number(double value)
    {
        var rounded = Math.Round(value, 4);
        return (rounded == 0 ? 0 : rounded).ToString("0.####", CultureInfo.InvariantCulture);
    }

    // Commands as chars, numbers as doubles; null when a character is neither.
    private static List<object>? Tokens(string data)
    {
        var tokens = new List<object>();
        var i = 0;
        while (i < data.Length)
        {
            var c = data[i];
            if (char.IsWhiteSpace(c) || c == ',')
            {
                i++;
            }
            else if ("MmLlHhVvCcSsQqTtAaZz".Contains(c, StringComparison.Ordinal))
            {
                tokens.Add(c);
                i++;
            }
            else if (c is '-' or '+' or '.' || char.IsAsciiDigit(c))
            {
                var begin = i;
                i++;
                var dot = c == '.';
                while (i < data.Length)
                {
                    var d = data[i];
                    if (char.IsAsciiDigit(d))
                    {
                        i++;
                    }
                    else if (d == '.' && !dot)
                    {
                        dot = true;
                        i++;
                    }
                    else if (d is 'e' or 'E')
                    {
                        i++;
                        if (i < data.Length && data[i] is '-' or '+')
                        {
                            i++;
                        }

                        dot = true;
                    }
                    else
                    {
                        break;
                    }
                }

                if (!double.TryParse(data.AsSpan(begin, i - begin), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    return null;
                }

                tokens.Add(number);
            }
            else
            {
                return null;
            }
        }

        return tokens;
    }
}
