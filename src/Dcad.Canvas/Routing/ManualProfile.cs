// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Routing;

/// <summary>
/// WR-04: a Manual wire whose end moved keeps its shape: the first or last segment stretches and the inner segments stay
/// where the user put them. The rule for when it can no longer do that is in docs/ui/schematic/items/routing.md.
/// </summary>
public static class ManualProfile
{
    private const double Epsilon = 1e-6;

    /// <summary>The path with its ends at <paramref name="start"/> and <paramref name="end"/>; null when the shape cannot be kept, and the wire goes back to automatic routing.</summary>
    /// <param name="path">The drawn path, both ends included.</param>
    /// <param name="start">Where the first end is now.</param>
    /// <param name="end">Where the last end is now.</param>
    public static IReadOnlyList<Point2>? Follow(IReadOnlyList<Point2> path, Point2 start, Point2 end)
    {
        ArgumentNullException.ThrowIfNull(path);
        var moved = WithoutRepeats(path); // a via point on top of an end says nothing about which way the wire leaves it
        if (moved.Count < 2)
        {
            return null;
        }

        var (firstBefore, lastBefore) = (moved[1] - moved[0], moved[^1] - moved[^2]);
        if (moved.Count > 2)
        {
            moved[1] = Stretched(moved[1], firstBefore, start);
            moved[^2] = Stretched(moved[^2], lastBefore, end);
        }

        moved[0] = start;
        moved[^1] = end;
        var kept = WithoutRepeats(moved);
        return kept.Count >= 2
            && Dot(kept[1] - kept[0], firstBefore) > 0
            && Dot(kept[^1] - kept[^2], lastBefore) > 0
            && IsOrthogonalAndForward(kept)
            ? kept
            : null;
    }

    /// <summary>The path with its inner segment <paramref name="segment"/> moved across itself to <paramref name="to"/> (WR-10), its
    /// neighbours stretching; null when that would turn the path back on itself or run the first or last segment backwards.</summary>
    /// <param name="path">The drawn path, both ends included.</param>
    /// <param name="segment">The index of the segment's first point.</param>
    /// <param name="to">Where the pointer is: only its coordinate across the segment counts.</param>
    public static IReadOnlyList<Point2>? MoveSegment(IReadOnlyList<Point2> path, int segment, Point2 to)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(segment, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(segment, path.Count - 3);
        var horizontal = Math.Abs(path[segment].Y - path[segment + 1].Y) < Epsilon;
        if (Math.Abs(horizontal ? to.Y - path[segment].Y : to.X - path[segment].X) < Epsilon)
        {
            return path; // along itself: nothing moved
        }

        var drawn = WithoutRepeats(path); // a via point on top of an end says nothing about which way the wire leaves it
        if (drawn.Count < 2)
        {
            return null;
        }

        var moved = path.ToList();
        moved[segment] = horizontal ? moved[segment] with { Y = to.Y } : moved[segment] with { X = to.X };
        moved[segment + 1] = horizontal ? moved[segment + 1] with { Y = to.Y } : moved[segment + 1] with { X = to.X };
        var (firstBefore, lastBefore) = (drawn[1] - drawn[0], drawn[^1] - drawn[^2]);
        var kept = WithoutRepeats(moved);
        return kept.Count >= 2
            && Dot(kept[1] - kept[0], firstBefore) > 0
            && Dot(kept[^1] - kept[^2], lastBefore) > 0
            && IsOrthogonalAndForward(kept)
            ? kept
            : null;
    }

    /// <summary>The neighbour of a moved end stays on its segment's line through that end, so only that segment changes length.</summary>
    private static Point2 Stretched(Point2 neighbour, Point2 segment, Point2 end)
    {
        if (Math.Abs(segment.Y) < Epsilon)
        {
            return neighbour with { Y = end.Y };
        }

        return Math.Abs(segment.X) < Epsilon ? neighbour with { X = end.X } : neighbour;
    }

    /// <summary>Without repeated points or points in the middle of a straight run: a collapsed segment leaves neither behind.</summary>
    private static List<Point2> WithoutRepeats(IReadOnlyList<Point2> points)
    {
        var kept = new List<Point2>(points.Count);
        foreach (var point in points)
        {
            if (kept.Count > 0 && Math.Abs(kept[^1].X - point.X) < Epsilon && Math.Abs(kept[^1].Y - point.Y) < Epsilon)
            {
                continue;
            }

            if (kept.Count > 1)
            {
                var (before, after) = (kept[^1] - kept[^2], point - kept[^1]);
                if (Math.Abs((before.X * after.Y) - (before.Y * after.X)) < Epsilon && Dot(before, after) > 0)
                {
                    kept[^1] = point;
                    continue;
                }
            }

            kept.Add(point);
        }

        return kept;
    }

    private static bool IsOrthogonalAndForward(List<Point2> path)
    {
        for (var i = 0; i + 1 < path.Count; i++)
        {
            var segment = path[i + 1] - path[i];
            if (Math.Abs(segment.X) > Epsilon && Math.Abs(segment.Y) > Epsilon)
            {
                return false;
            }

            if (i + 2 < path.Count && Dot(segment, path[i + 2] - path[i + 1]) < -Epsilon)
            {
                return false;
            }
        }

        return true;
    }

    private static double Dot(Point2 a, Point2 b) => (a.X * b.X) + (a.Y * b.Y);
}
