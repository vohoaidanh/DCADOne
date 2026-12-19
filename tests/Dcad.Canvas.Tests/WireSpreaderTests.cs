// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.Canvas.Routing;
using Dcad.Core;

namespace Dcad.Canvas.Tests;

/// <summary>CR-47: automatic wires keep apart (docs/ui/schematic/items/routing.md).</summary>
public sealed class WireSpreaderTests
{
    private static SpreadWire Auto(Point2 from, Direction leaving, Point2 to, Direction leavingTo) =>
        new(WireRouter.Route(from, leaving, to, leavingTo), leaving, leavingTo, Moves: true);

    /// <summary>A symmetric Z: out to the right, across at the middle, in from the left.</summary>
    private static SpreadWire Z(double y, double toY, double x = 0, double toX = 50) => Auto(new(x, y), Direction.Right, new(toX, toY), Direction.Left);

    [Fact]
    public void WiresThatDoNotMeet_AreDrawnAsRouted()
    {
        SpreadWire[] wires = [Z(0, 10), Z(20, 30)];

        Assert.Equal(wires.Select(w => w.Points), WireSpreader.Spread(wires, []));
    }

    [Fact]
    public void TheLaterWire_MovesOneStepBesideTheEarlier()
    {
        SpreadWire[] wires = [Z(0, 50), Z(5, 55)];

        var paths = WireSpreader.Spread(wires, []);

        Assert.Equal(wires[0].Points, paths[0]);
        // To the side where the two do not cross.
        Assert.Equal([new(0, 5), new(22.5, 5), new(22.5, 55), new(50, 55)], paths[1]);
    }

    [Fact]
    public void ABundle_LiesSideBySide_WithNoCrossing()
    {
        SpreadWire[] wires = [.. Enumerable.Range(0, 5).Select(i => Z(i * 5, 50 + (i * 5)))];

        var paths = WireSpreader.Spread(wires, []);

        AssertApart(paths);
        Assert.Equal([25, 22.5, 20, 17.5, 15], paths.Select(p => p[1].X));
    }

    [Fact]
    public void AWireShapedByHand_StaysAndTheOthersKeepClearOfIt()
    {
        var shaped = new SpreadWire([new(0, 5), new(25, 5), new(25, 55), new(50, 55)], Direction.Right, Direction.Left, Moves: false);

        var paths = WireSpreader.Spread([Z(0, 50), shaped], []);

        Assert.Same(shaped.Points, paths[1]);
        AssertApart(paths);
    }

    [Fact]
    public void TwoWiresOfOnePin_ShareItsStubOnly()
    {
        SpreadWire[] wires = [Z(0, 0), Z(0, 40)];

        var paths = WireSpreader.Spread(wires, []);

        Assert.Equal([new(0, 0), new(50, 0)], paths[0]);
        Assert.Equal([new(0, 0), new(2.5, 0), new(2.5, 40), new(50, 40)], paths[1]);
        Assert.Equal(0, WireSpreader.OverlapMm(paths[0], paths[1]));
    }

    [Fact]
    public void WithNoFreeLineInReach_TheWireStays()
    {
        // Every line within 15 mm to either side is taken by a wire shaped by hand.
        var taken = Enumerable.Range(-6, 13).Select(i => 25 + (i * 2.5))
            .Select(x => new SpreadWire([new(x, -10), new(x, 60)], Direction.Up, Direction.Down, Moves: false));
        var wire = Z(0, 50);

        Assert.Equal(wire.Points, WireSpreader.Spread([.. taken, wire], [])[^1]);
    }

    [Fact]
    public void ARun_IsNotMovedIntoASymbol()
    {
        SpreadWire[] wires = [Z(0, 50), Z(5, 55)];

        var paths = WireSpreader.Spread(wires, [new Rect2(15, 20, 23, 30)]);

        AssertApart(paths);
        Assert.False(paths[1][1].X is >= 15 and <= 23, $"{paths[1][1].X}");
    }

    [Fact]
    public void EveryPath_KeepsItsEndsAndItsStubs_AndNoneLiesOnAnother()
    {
        var random = new Random(47);
        for (var page = 0; page < 50; page++)
        {
            var wires = Enumerable.Range(0, 12).Select(i => Z(i * 5, 5 * random.Next(0, 24), toX: 100 + (5 * random.Next(0, 3)))).ToList();

            var paths = WireSpreader.Spread(wires, []);

            Assert.Equal(paths, WireSpreader.Spread(wires, [])); // the same page, the same drawing
            foreach (var (wire, path) in wires.Zip(paths))
            {
                Assert.Equal((wire.Points[0], wire.Points[^1], wire.Points.Count), (path[0], path[^1], path.Count));
                Assert.True(path[1].X - path[0].X >= WireRouter.StubMm && path[^1].X - path[^2].X >= WireRouter.StubMm);
            }
        }
    }

    private static void AssertApart(IReadOnlyList<IReadOnlyList<Point2>> paths)
    {
        for (var i = 0; i < paths.Count; i++)
        {
            for (var j = i + 1; j < paths.Count; j++)
            {
                Assert.Equal(0, WireSpreader.OverlapMm(paths[i], paths[j]));
            }
        }
    }
}

/// <summary>Measured alone, like the router (<see cref="WireRouterBudgetTests"/>).</summary>
[Collection(nameof(RouterBudget))]
public sealed class WireSpreaderBudgetTests
{
    /// <summary>500 wires on one page, far more than can be read, drawn again at every edit: 25 pairs of connectors with 20 wires
    /// each, a third of them in another order on the far side, two wires on every fifth pin.</summary>
    [Fact]
    public void FiveHundredWires_TakeUnder50ms()
    {
        var random = new Random(47);
        var wires = new List<SpreadWire>();
        var bodies = new List<Rect2>();
        for (var block = 0; block < 25; block++)
        {
            var (x, y) = (block % 5 * 120.0, block / 5 * 110.0);
            bodies.AddRange([new Rect2(x - 10, y, x, y + 100), new Rect2(x + 80, y, x + 90, y + 100)]);
            for (var i = 0; i < 20; i++)
            {
                var (from, to) = (new Point2(x, y + (5 * (i % 5 == 4 ? i - 1 : i))), new Point2(x + 80, y + (5 * (i % 3 == 0 ? random.Next(0, 20) : i))));
                wires.Add(new SpreadWire(WireRouter.Route(from, Direction.Right, to, Direction.Left), Direction.Right, Direction.Left, Moves: true));
            }
        }

        var best = double.MaxValue;
        for (var run = 0; run < 5; run++)
        {
            var watch = Stopwatch.StartNew();
            WireSpreader.Spread(wires, bodies);
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }

#if DEBUG
        const double BudgetMs = 150;
#else
        const double BudgetMs = 50;
#endif
        Assert.True(best < BudgetMs, $"{best:0.0} ms");
    }
}
