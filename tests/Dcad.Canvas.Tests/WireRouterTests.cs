// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.Canvas.Routing;
using Dcad.Core;

namespace Dcad.Canvas.Tests;

/// <summary>WR-02: the rules of an automatic path, for all 16 direction pairs at every relative position.</summary>
public sealed class WireRouterTests
{
    private static readonly Direction[] Directions = [Direction.Left, Direction.Right, Direction.Up, Direction.Down];

    private static readonly Point2 A = new(0, 0);

    /// <summary>Left, right, above, below, the four diagonals, close by, and far off.</summary>
    private static readonly Point2[] Places =
    [
        new(30, 0), new(-30, 0), new(0, 30), new(0, -30),
        new(30, 20), new(-30, 20), new(30, -20), new(-30, -20),
        new(5, 0), new(-5, 0), new(0, 5), new(0, -5),
        new(2.5, 2.5), new(-2.5, 2.5), new(2.5, -2.5), new(-2.5, -2.5),
        new(5, 2.5), new(2.5, 5), new(-7.5, 12.5), new(200, -130),
    ];

    public static TheoryData<Direction, Direction> AllPairs()
    {
        var data = new TheoryData<Direction, Direction>();
        foreach (var from in Directions)
        {
            foreach (var to in Directions)
            {
                data.Add(from, to);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void EveryPath_KeepsTheRules(Direction leaving, Direction leavingTo)
    {
        foreach (var b in Places)
        {
            var path = WireRouter.Route(A, leaving, b, leavingTo);
            var name = $"{leaving} to {leavingTo}, {b}";

            Assert.True(path.Count >= 2, name);
            Assert.Equal(A, path[0]);
            Assert.Equal(b, path[^1]);
            Assert.True(path.Count - 2 <= 4, $"{name}: {path.Count - 2} bends");
            for (var i = 0; i + 1 < path.Count; i++)
            {
                Assert.True(path[i].X == path[i + 1].X || path[i].Y == path[i + 1].Y, $"{name}: a slant");
                Assert.True(path[i] != path[i + 1], $"{name}: a repeated point");
            }

            for (var i = 0; i + 2 < path.Count; i++)
            {
                var (u, v) = (path[i + 1] - path[i], path[i + 2] - path[i + 1]);
                Assert.True((u.X * v.X) + (u.Y * v.Y) == 0, $"{name}: straight on or back at {path[i + 1]}");
            }

            AssertOnGrid(path, name);
        }
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void APathLeavesAndArrivesAlongItsDirections_ForAStub(Direction leaving, Direction leavingTo)
    {
        foreach (var b in Places.Where(p => !Faces(leaving, p, leavingTo) && !TooClose(leaving, p, leavingTo)))
        {
            var path = WireRouter.Route(A, leaving, b, leavingTo);

            AssertLeaves(path[0], path[1], leaving);
            AssertLeaves(path[^1], path[^2], leavingTo);
        }
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void APath_NeverRunsOverItself(Direction leaving, Direction leavingTo)
    {
        foreach (var b in Places)
        {
            var path = WireRouter.Route(A, leaving, b, leavingTo);
            for (var i = 0; i + 1 < path.Count; i++)
            {
                for (var j = i + 2; j + 1 < path.Count; j++)
                {
                    var overlapX = Math.Max(Math.Min(path[i].X, path[i + 1].X), Math.Min(path[j].X, path[j + 1].X))
                        <= Math.Min(Math.Max(path[i].X, path[i + 1].X), Math.Max(path[j].X, path[j + 1].X));
                    var overlapY = Math.Max(Math.Min(path[i].Y, path[i + 1].Y), Math.Min(path[j].Y, path[j + 1].Y))
                        <= Math.Min(Math.Max(path[i].Y, path[i + 1].Y), Math.Max(path[j].Y, path[j + 1].Y));
                    Assert.False(overlapX && overlapY, $"{leaving} to {leavingTo}, {b}: segments {i} and {j} touch");
                }
            }
        }
    }

    [Fact]
    public void ThePath_IsDeterministic()
    {
        var first = WireRouter.Route(A, Direction.Right, new Point2(30, 20), Direction.Left);
        var second = WireRouter.Route(A, Direction.Right, new Point2(30, 20), Direction.Left);

        Assert.Equal(first, second);
    }

    [Fact]
    public void FacingOnOneLine_IsStraight_HoweverClose()
    {
        Assert.Equal([A, new Point2(30, 0)], WireRouter.Route(A, Direction.Right, new Point2(30, 0), Direction.Left));
        Assert.Equal([A, new Point2(2.5, 0)], WireRouter.Route(A, Direction.Right, new Point2(2.5, 0), Direction.Left));
        Assert.Equal([A, new Point2(0, 30)], WireRouter.Route(A, Direction.Up, new Point2(0, 30), Direction.Down));
    }

    [Fact]
    public void Facing_WithAnOffset_IsASymmetricZ()
    {
        var path = WireRouter.Route(A, Direction.Right, new Point2(30, 20), Direction.Left);

        Assert.Equal([A, new Point2(15, 0), new Point2(15, 20), new Point2(30, 20)], path);
    }

    [Fact]
    public void AZsMiddle_StaysOnTheGrid()
    {
        var path = WireRouter.Route(A, Direction.Right, new Point2(25, 20), Direction.Left);

        Assert.Equal(12.5, path[1].X);
        path = WireRouter.Route(A, Direction.Right, new Point2(27.5, 20), Direction.Left);
        Assert.Equal(15, path[1].X); // 13.75 goes to the next grid line
    }

    [Fact]
    public void WhereOneBendWillDo_ItIsOneBend()
    {
        var path = WireRouter.Route(A, Direction.Right, new Point2(30, -20), Direction.Up);

        Assert.Equal([A, new Point2(30, 0), new Point2(30, -20)], path);
    }

    [Fact]
    public void BothOutTheSameWay_IsAU_PastTheFurtherStub()
    {
        var path = WireRouter.Route(A, Direction.Right, new Point2(30, 20), Direction.Right);

        Assert.Equal([A, new Point2(32.5, 0), new Point2(32.5, 20), new Point2(30, 20)], path);
    }

    [Fact]
    public void BackToBack_GoesAround()
    {
        var path = WireRouter.Route(A, Direction.Right, new Point2(-30, 0), Direction.Left);

        Assert.Equal(6, path.Count);
        Assert.Equal(new Point2(2.5, 0), path[1]);
        Assert.Equal(new Point2(-32.5, 0), path[^2]);
    }

    [Fact]
    public void EndsOnTopOfEachOther_StillGiveADrawing()
    {
        var path = WireRouter.Route(A, Direction.Right, A, Direction.Right);

        Assert.True(path.Count >= 2);
        Assert.Equal(A, path[0]);
        Assert.Equal(A, path[^1]);
    }

    [Fact]
    public void FacingOneStepApart_TakesOneBend()
    {
        Assert.Equal([A, new Point2(2.5, 0), new Point2(2.5, 2.5)], WireRouter.Route(A, Direction.Right, new Point2(2.5, 2.5), Direction.Left));
    }

    [Theory]
    [InlineData(10, 2, Direction.Right)]
    [InlineData(-10, 2, Direction.Left)]
    [InlineData(2, 10, Direction.Up)]
    [InlineData(2, -10, Direction.Down)]
    public void Toward_TakesTheLongerAxis(double x, double y, Direction expected) =>
        Assert.Equal(expected, WireRouter.Toward(A, new Point2(x, y)));

    /// <summary>One grid step apart on both axes and facing: their stubs would cross, so these take one bend (routing.md).</summary>
    private static bool TooClose(Direction leaving, Point2 b, Direction leavingTo) =>
        leavingTo == WireRouter.Opposite(leaving) && Math.Abs(b.X) == 2.5 && Math.Abs(b.Y) == 2.5;

    private static bool Faces(Direction leaving, Point2 b, Direction leavingTo)
    {
        var (o, p) = (WireRouter.Vector(leaving), WireRouter.Vector(leavingTo));
        return o.X == -p.X && o.Y == -p.Y && (b.X * o.Y) - (b.Y * o.X) == 0 && (b.X * o.X) + (b.Y * o.Y) >= 0;
    }

    private static void AssertLeaves(Point2 from, Point2 next, Direction direction)
    {
        var o = WireRouter.Vector(direction);
        var (dx, dy) = (next.X - from.X, next.Y - from.Y);
        Assert.Equal(0, (dx * o.Y) - (dy * o.X));
        Assert.True((dx * o.X) + (dy * o.Y) >= WireRouter.StubMm, $"{from} -> {next}, {direction}");
    }

    private static void AssertOnGrid(IReadOnlyList<Point2> path, string name)
    {
        foreach (var p in path)
        {
            Assert.True(Math.Abs(p.X / 2.5 - Math.Round(p.X / 2.5)) < 1e-9 && Math.Abs(p.Y / 2.5 - Math.Round(p.Y / 2.5)) < 1e-9, $"{name}: {p} is off the grid");
        }
    }
}

/// <summary>Measured alone: the other tests of this assembly run in parallel and would measure each other.</summary>
[CollectionDefinition(nameof(RouterBudget), DisableParallelization = true)]
public sealed class RouterBudget;

[Collection(nameof(RouterBudget))]
public sealed class WireRouterBudgetTests
{
    private static readonly Direction[] Directions = [Direction.Left, Direction.Right, Direction.Up, Direction.Down];

    private static readonly Point2 A = new(0, 0);

    private static readonly Point2[] Places = [new(30, 0), new(-30, 20), new(0, -30), new(5, 2.5), new(200, -130)];

    /// <summary>Budget of WR-02: 10 000 routes in under 50 ms. Measured on the best of five, so a busy machine does not fail it.</summary>
    [Fact]
    public void TenThousandRoutes_TakeUnder50ms()
    {
        var best = double.MaxValue;
        for (var run = 0; run < 5; run++)
        {
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 10_000; i++)
            {
                WireRouter.Route(A, Directions[i % 4], Places[i % Places.Length], Directions[(i / 4) % 4]);
            }

            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }

        // The budget is for the optimized build; a Debug build runs the same code about three times slower.
#if DEBUG
        const double BudgetMs = 150;
#else
        const double BudgetMs = 50;
#endif
        Assert.True(best < BudgetMs, $"{best:0.0} ms");
    }
}
