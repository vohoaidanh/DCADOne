// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// WR-16: where a wire's number sits. By default centred on its longest horizontal segment, else its longest segment; a
/// dragged one is that place plus an offset along the wire. The text runs with its segment, 1 mm clear of the line.
/// </summary>
public static class WireLabels
{
    private const double ClearanceMm = 1;

    /// <summary>How far along <paramref name="points"/> the number sits by default, from the first end.</summary>
    public static double DefaultDistance(IReadOnlyList<Point2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var best = -1;
        var bestLength = -1.0;
        var bestHorizontal = false;
        for (var i = 0; i + 1 < points.Count; i++)
        {
            var length = Length(points[i], points[i + 1]);
            var horizontal = length > 0 && points[i].Y == points[i + 1].Y; // a segment of no length runs no way at all
            if ((horizontal && !bestHorizontal) || (horizontal == bestHorizontal && length > bestLength))
            {
                (best, bestLength, bestHorizontal) = (i, length, horizontal);
            }
        }

        var before = 0.0;
        for (var i = 0; i < best; i++)
        {
            before += Length(points[i], points[i + 1]);
        }

        return before + (bestLength / 2);
    }

    /// <summary>How far along <paramref name="points"/> the point nearest <paramref name="point"/> is.</summary>
    public static double DistanceAlong(IReadOnlyList<Point2> points, Point2 point)
    {
        ArgumentNullException.ThrowIfNull(points);
        var (distance, best, walked) = (0.0, double.PositiveInfinity, 0.0);
        for (var i = 0; i + 1 < points.Count; i++)
        {
            var (a, b) = (points[i], points[i + 1]);
            var length = Length(a, b);
            var t = length == 0 ? 0 : Math.Clamp((((point.X - a.X) * (b.X - a.X)) + ((point.Y - a.Y) * (b.Y - a.Y))) / (length * length), 0, 1);
            var (x, y) = (a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
            var gap = ((x - point.X) * (x - point.X)) + ((y - point.Y) * (y - point.Y));
            if (gap < best)
            {
                (best, distance) = (gap, walked + (length * t));
            }

            walked += length;
        }

        return distance;
    }

    /// <summary>The number's place <paramref name="offset"/> from its default: where its text starts, whether it runs up its segment, and its bounds.</summary>
    public static (Point2 Position, bool Vertical, Rect2 Bounds) Place(IReadOnlyList<Point2> points, double offset, string text, double heightMm)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(text);
        var total = 0.0;
        for (var i = 0; i + 1 < points.Count; i++)
        {
            total += Length(points[i], points[i + 1]);
        }

        var left = Math.Clamp(DefaultDistance(points) + offset, 0, total);
        var width = SceneBuilder.TextWidth(text, heightMm);
        for (var i = 0; i + 1 < points.Count; i++)
        {
            var (a, b) = (points[i], points[i + 1]);
            var length = Length(a, b);
            if (left > length && i + 2 < points.Count)
            {
                left -= length;
                continue;
            }

            var t = length == 0 ? 0 : Math.Min(left / length, 1);
            var (x, y) = (a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
            if (Math.Abs(a.Y - b.Y) >= Math.Abs(a.X - b.X) && length > 0)
            {
                // Reads upward, on the left of the line: the baseline sits a clearance from it.
                var position = new Point2(x - ClearanceMm, y - (width / 2));
                return (position, true, new Rect2(position.X - heightMm, position.Y, position.X, position.Y + width));
            }

            var start = new Point2(x - (width / 2), y + ClearanceMm);
            return (start, false, new Rect2(start.X, start.Y, start.X + width, start.Y + heightMm));
        }

        return (points[0], false, new Rect2(points[0].X, points[0].Y, points[0].X + width, points[0].Y + heightMm));
    }

    /// <summary>True length: a Manual wire can slant until SE-07 and SE-08 keep it square.</summary>
    private static double Length(Point2 a, Point2 b) => Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)));
}
