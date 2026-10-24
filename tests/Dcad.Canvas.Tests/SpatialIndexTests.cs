// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.Core;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T2: R-tree spatial index (docs/03-architecture.md section 4).</summary>
public sealed class SpatialIndexTests
{
    [Fact]
    public void Query_IsExact_OnAVerticalColumn()
    {
        // A tall pin column (ECU connector, terminal strip): items share X and differ only in Y.
        var index = new SpatialIndex<int>();
        for (var i = 0; i < 2000; i++)
        {
            index.Insert(new Rect2(10, i * 2.5, 12, i * 2.5 + 1), i);
        }

        Assert.Equal([400], index.Query(new Rect2(9, 1000, 13, 1000.5)).ToList());
        Assert.Equal(Enumerable.Range(100, 4), index.Query(new Rect2(0, 250, 20, 258.5)).Order());
        Assert.Equal(1999, index.Nearest(new Point2(11, 5000)));
    }

    [Fact]
    public void Query_MatchesBruteForce_OnRandomData()
    {
        var random = new Random(42);
        var index = new SpatialIndex<int>();
        var items = new List<Rect2>();

        for (var i = 0; i < 2000; i++)
        {
            var x = random.NextDouble() * 1000;
            var y = random.NextDouble() * 1000;
            var rect = new Rect2(x, y, x + random.NextDouble() * 5, y + random.NextDouble() * 5);
            items.Add(rect);
            index.Insert(rect, i);
        }

        for (var q = 0; q < 50; q++)
        {
            var qx = random.NextDouble() * 1000;
            var qy = random.NextDouble() * 1000;
            var query = new Rect2(qx, qy, qx + 20, qy + 20);

            var expected = new HashSet<int>();
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].Intersects(query))
                {
                    expected.Add(i);
                }
            }

            var actual = index.Query(query).ToHashSet();
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void Remove_StopsItemFromBeingReturned()
    {
        var index = new SpatialIndex<string>();
        var rect = new Rect2(0, 0, 10, 10);
        index.Insert(rect, "a");
        index.Insert(new Rect2(100, 100, 110, 110), "b");

        var removed = index.Remove(rect, "a");

        Assert.True(removed);
        Assert.Equal(1, index.Count);
        Assert.DoesNotContain("a", index.Query(new Rect2(-5, -5, 15, 15)));
    }

    [Fact]
    public void Remove_UnknownItem_ReturnsFalse()
    {
        var index = new SpatialIndex<string>();
        index.Insert(new Rect2(0, 0, 10, 10), "a");

        Assert.False(index.Remove(new Rect2(0, 0, 10, 10), "missing"));
        Assert.Equal(1, index.Count);
    }

    [Fact]
    public void Nearest_ReturnsClosestItem_OnRandomData()
    {
        var random = new Random(7);
        var index = new SpatialIndex<int>();
        var centers = new List<Point2>();

        for (var i = 0; i < 500; i++)
        {
            var x = random.NextDouble() * 1000;
            var y = random.NextDouble() * 1000;
            centers.Add(new Point2(x, y));
            index.Insert(new Rect2(x, y, x, y), i);
        }

        for (var q = 0; q < 20; q++)
        {
            var probe = new Point2(random.NextDouble() * 1000, random.NextDouble() * 1000);

            var expectedIndex = 0;
            var expectedDistance = double.PositiveInfinity;
            for (var i = 0; i < centers.Count; i++)
            {
                var dx = centers[i].X - probe.X;
                var dy = centers[i].Y - probe.Y;
                var d = dx * dx + dy * dy;
                if (d < expectedDistance)
                {
                    expectedDistance = d;
                    expectedIndex = i;
                }
            }

            var actual = index.Nearest(probe);
            var actualDistance = Math.Pow(centers[actual].X - probe.X, 2) + Math.Pow(centers[actual].Y - probe.Y, 2);

            // Ties are possible; compare distances rather than requiring the identical index.
            Assert.Equal(expectedDistance, actualDistance, 1e-6);
        }
    }

    [Fact]
    public void Nearest_OnEmptyIndex_ReturnsDefault()
    {
        var index = new SpatialIndex<string>();

        Assert.Null(index.Nearest(Point2.Origin));
    }

    [Fact]
    public void Query_OnEmptyRegion_ReturnsEmpty()
    {
        var index = new SpatialIndex<int>();
        index.Insert(new Rect2(0, 0, 10, 10), 1);

        Assert.Empty(index.Query(new Rect2(1000, 1000, 1010, 1010)));
    }

    [Fact]
    public void Query_OnOneHundredThousandItems_CompletesUnderOneMillisecond()
    {
        var random = new Random(123);
        var index = new SpatialIndex<int>();
        for (var i = 0; i < 100_000; i++)
        {
            var x = random.NextDouble() * 10_000;
            var y = random.NextDouble() * 10_000;
            index.Insert(new Rect2(x, y, x + 1, y + 1), i);
        }

        var query = new Rect2(5000, 5000, 5100, 5100);

        // Warm up JIT before timing.
        _ = index.Query(query).ToList();

        var stopwatch = Stopwatch.StartNew();
        _ = index.Query(query).ToList();
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed.TotalMilliseconds < 1.0,
            $"Query took {stopwatch.Elapsed.TotalMilliseconds} ms, expected < 1 ms (docs/10-implementation-plan.md M4-T2).");
    }
}
