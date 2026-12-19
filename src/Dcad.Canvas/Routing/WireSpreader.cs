// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Routing;

/// <summary>One wire of a page, as <see cref="WireSpreader"/> sees it.</summary>
/// <param name="Points">Its path, both ends included.</param>
/// <param name="StartLeaving">The way it leaves its first end.</param>
/// <param name="EndLeaving">The way it leaves its last end.</param>
/// <param name="Moves">An automatic wire; one shaped by hand stays where it is and the others keep clear of it.</param>
public sealed record SpreadWire(IReadOnlyList<Point2> Points, Direction StartLeaving, Direction EndLeaving, bool Moves);

/// <summary>
/// CR-47: automatic wires that lie on another wire move beside it, a grid step at a time. Only the inner runs of a path move, so
/// its ends and its stubs stay. A pure function of the wires and their order, so the screen and the PDF draw the same page.
/// The rules and their numbers are in docs/ui/schematic/items/routing.md.
/// </summary>
public static class WireSpreader
{
    /// <summary>How far a run goes to find a free line.</summary>
    public const double ReachMm = 15;

    private const double StepMm = 2.5;
    private const double Epsilon = 1e-6;

    /// <summary>A corner on another wire's run reads as a joint as much as a short run on it does.</summary>
    private const double TouchMm = StepMm;

    /// <summary>The first pass gives way to the wires before it, the others look at every wire.</summary>
    private const int Passes = 3;

    /// <summary>The paths of <paramref name="wires"/>, in their order, kept apart where there is room.</summary>
    /// <param name="wires">Every wire of the page. An earlier one keeps its place before a later one.</param>
    /// <param name="bodies">What a run is not moved into: the symbols of the page.</param>
    public static IReadOnlyList<IReadOnlyList<Point2>> Spread(IReadOnlyList<SpreadWire> wires, IReadOnlyList<Rect2> bodies)
    {
        ArgumentNullException.ThrowIfNull(wires);
        ArgumentNullException.ThrowIfNull(bodies);
        var page = new Page(wires, bodies);
        var movable = Enumerable.Range(0, wires.Count).Where(i => wires[i].Moves && wires[i].Points.Count > 3).ToList();
        foreach (var index in movable)
        {
            page.IsPlaced[index] = false;
        }

        for (var pass = 0; pass < Passes; pass++)
        {
            var changed = false;
            foreach (var index in movable)
            {
                changed |= page.Place(index);
                page.IsPlaced[index] = true;
            }

            if (pass > 0 && !changed)
            {
                break;
            }
        }

        return page.Paths;
    }

    /// <summary>The path of one more wire on a page whose other wires stay: what a tool shows before the wire is drawn or moved.</summary>
    public static IReadOnlyList<Point2> Beside(SpreadWire wire, IReadOnlyList<IReadOnlyList<Point2>> others, IReadOnlyList<Rect2> bodies)
    {
        ArgumentNullException.ThrowIfNull(wire);
        ArgumentNullException.ThrowIfNull(others);
        return Spread([.. others.Select(points => new SpreadWire(points, default, default, Moves: false)), wire], bodies)[^1];
    }

    /// <summary>How long <paramref name="a"/> and <paramref name="b"/> run on top of each other, the stub of a pin they share left out.</summary>
    public static double OverlapMm(IReadOnlyList<Point2> a, IReadOnlyList<Point2> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var total = 0.0;
        for (var i = 0; i + 1 < a.Count; i++)
        {
            for (var j = 0; j + 1 < b.Count; j++)
            {
                total += Meet(a, i, b, j).Overlap;
            }
        }

        return total;
    }

    /// <summary>How run <paramref name="i"/> of one wire meets run <paramref name="j"/> of another.</summary>
    private static (double Overlap, bool Touches, bool Crosses) Meet(IReadOnlyList<Point2> a, int i, IReadOnlyList<Point2> b, int j)
    {
        var (a1, a2, b1, b2) = (a[i], a[i + 1], b[j], b[j + 1]);
        var (minX, maxX) = (Math.Max(Math.Min(a1.X, a2.X), Math.Min(b1.X, b2.X)), Math.Min(Math.Max(a1.X, a2.X), Math.Max(b1.X, b2.X)));
        var (minY, maxY) = (Math.Max(Math.Min(a1.Y, a2.Y), Math.Min(b1.Y, b2.Y)), Math.Min(Math.Max(a1.Y, a2.Y), Math.Max(b1.Y, b2.Y)));
        if (minX > maxX + Epsilon || minY > maxY + Epsilon)
        {
            return default;
        }

        var length = Math.Max(maxX - minX, maxY - minY);
        var (aFlat, bFlat) = (Math.Abs(a1.Y - a2.Y) < Epsilon, Math.Abs(b1.Y - b2.Y) < Epsilon);
        if (aFlat == bFlat)
        {
            // On one line. Wires of one pin leave it together for the length of its stub.
            return length < Epsilon ? default : (SharesEnd(a, i, b, j) ? Math.Max(0, length - WireRouter.StubMm) : length, false, false);
        }

        var at = new Point2(minX, minY);
        if (IsEnd(a, at) && IsEnd(b, at))
        {
            return default; // a shared pin
        }

        var crosses = !Same(at, a1) && !Same(at, a2) && !Same(at, b1) && !Same(at, b2);
        return (0, !crosses, crosses);
    }

    /// <summary>Both runs start at a pin the two wires share; on one line they can only leave it the same way to overlap.</summary>
    private static bool SharesEnd(IReadOnlyList<Point2> a, int i, IReadOnlyList<Point2> b, int j) =>
        (i == 0 && IsEndOfRun(a[0], b, j)) || (i == a.Count - 2 && IsEndOfRun(a[^1], b, j));

    private static bool IsEndOfRun(Point2 end, IReadOnlyList<Point2> path, int run) =>
        (run == 0 && Same(end, path[0])) || (run == path.Count - 2 && Same(end, path[^1]));

    private static bool IsEnd(IReadOnlyList<Point2> path, Point2 at) => Same(path[0], at) || Same(path[^1], at);

    private static bool Same(Point2 a, Point2 b) => Math.Abs(a.X - b.X) < Epsilon && Math.Abs(a.Y - b.Y) < Epsilon;

    private static Rect2 BoundsOf(IReadOnlyList<Point2> path)
    {
        var box = Rect2.FromCorners(path[0], path[1]);
        for (var i = 2; i < path.Count; i++)
        {
            box = box.Union(Rect2.FromCorners(path[i], path[i]));
        }

        return box;
    }

    /// <summary>What speaks against a path, worst first: symbols it runs through, how long it lies on wires, wires it crosses, how far it moved.</summary>
    private readonly record struct Cost(int Bodies, double On, int Crossings, double Moved) : IComparable<Cost>
    {
        public static Cost Worst { get; } = new(int.MaxValue, double.MaxValue, int.MaxValue, double.MaxValue);

        public int CompareTo(Cost other)
        {
            if (Bodies != other.Bodies)
            {
                return Bodies.CompareTo(other.Bodies);
            }

            if (Math.Abs(On - other.On) > Epsilon)
            {
                return On.CompareTo(other.On);
            }

            return Crossings != other.Crossings ? Crossings.CompareTo(other.Crossings)
                : Math.Abs(Moved - other.Moved) > Epsilon ? Moved.CompareTo(other.Moved) : 0;
        }
    }

    private sealed class Page
    {
        private readonly IReadOnlyList<SpreadWire> _wires;
        private readonly IReadOnlyList<Rect2> _bodies;
        private readonly Rect2[] _bounds;

        public Page(IReadOnlyList<SpreadWire> wires, IReadOnlyList<Rect2> bodies)
        {
            _wires = wires;
            _bodies = bodies;
            Paths = [.. wires.Select(w => w.Points)];
            _bounds = [.. Paths.Select(BoundsOf)];
            IsPlaced = new bool[wires.Count];
            Array.Fill(IsPlaced, true);
        }

        public IReadOnlyList<Point2>[] Paths { get; }

        /// <summary>The wires the one being placed gives way to.</summary>
        public bool[] IsPlaced { get; }

        /// <summary>Moves wire <paramref name="index"/> off the wires it lies on, if there is a better place; true when its path changed.</summary>
        public bool Place(int index)
        {
            var current = Paths[index];
            var reach = _bounds[index].Union(BoundsOf(_wires[index].Points));
            reach = new Rect2(reach.MinX - ReachMm, reach.MinY - ReachMm, reach.MaxX + ReachMm, reach.MaxY + ReachMm);
            var near = new List<IReadOnlyList<Point2>>();
            var isOn = false;
            for (var i = 0; i < Paths.Length; i++)
            {
                if (i != index && IsPlaced[i] && Meets(_bounds[i], reach))
                {
                    near.Add(Paths[i]);
                    isOn = isOn || (Meets(_bounds[i], _bounds[index]) && LiesOn(current, Paths[i]));
                }
            }

            if (!isOn)
            {
                return false;
            }

            var around = new Surroundings(near, [.. _bodies.Where(b => Meets(b, reach))]);

            // From the router's own path each time, so a wire never drifts further than its reach.
            var routed = _wires[index].Points;
            var (best, cost) = (routed, around.CostOf(routed, 0, Cost.Worst));
            var sharesPin = near.Any(other => IsEnd(other, routed[0]) || IsEnd(other, routed[^1]));
            for (var run = 1; run + 2 < routed.Count; run++)
            {
                Try(index, routed, run, 0, around, sharesPin, ref best, ref cost);
            }

            if (cost.On > Epsilon)
            {
                for (var first = 1; first + 3 < routed.Count; first++)
                {
                    foreach (var moved in Moves(routed, first, _wires[index], sharesPin))
                    {
                        for (var second = first + 1; second + 2 < routed.Count; second++)
                        {
                            Try(index, moved.Path, second, moved.By, around, sharesPin, ref best, ref cost);
                        }
                    }
                }
            }

            if (SamePath(best, current))
            {
                return false;
            }

            Paths[index] = best;
            _bounds[index] = BoundsOf(best);
            return true;
        }

        private void Try(
            int index,
            IReadOnlyList<Point2> path,
            int run,
            double movedBefore,
            Surroundings around,
            bool sharesPin,
            ref IReadOnlyList<Point2> best,
            ref Cost cost)
        {
            var wire = _wires[index];
            foreach (var (candidate, by) in Moves(path, run, wire, sharesPin))
            {
                if (WireRouter.IsValid(candidate, wire.StartLeaving, wire.EndLeaving)
                    && around.CostOf(candidate, movedBefore + by, cost) is var found && found.CompareTo(cost) < 0)
                {
                    (best, cost) = (candidate, found);
                }
            }
        }

        /// <summary>The path with one run moved: a step at a time to either side, and, for wires that share a pin, right beside the stub.</summary>
        private static IEnumerable<(Point2[] Path, double By)> Moves(IReadOnlyList<Point2> path, int run, SpreadWire wire, bool sharesPin)
        {
            var isFlat = Math.Abs(path[run].Y - path[run + 1].Y) < Epsilon;
            for (var by = StepMm; by <= ReachMm + Epsilon; by += StepMm)
            {
                yield return (Moved(path, run, isFlat, by), by);
                yield return (Moved(path, run, isFlat, -by), by);
            }

            if (sharesPin && run == 1)
            {
                yield return ToStub(path[0], wire.StartLeaving);
            }

            if (sharesPin && run + 3 == path.Count)
            {
                yield return ToStub(path[^1], wire.EndLeaving);
            }

            (Point2[] Path, double By) ToStub(Point2 end, Direction leaving)
            {
                var out1 = WireRouter.Vector(leaving);
                var by = isFlat ? end.Y + (out1.Y * WireRouter.StubMm) - path[run].Y : end.X + (out1.X * WireRouter.StubMm) - path[run].X;
                return (Moved(path, run, isFlat, by), Math.Abs(by));
            }
        }

        private static Point2[] Moved(IReadOnlyList<Point2> path, int run, bool isFlat, double by)
        {
            var moved = path.ToArray();
            var delta = isFlat ? new Point2(0, by) : new Point2(by, 0);
            moved[run] += delta;
            moved[run + 1] += delta;
            return moved;
        }

        private static bool SamePath(IReadOnlyList<Point2> a, IReadOnlyList<Point2> b) =>
            a.Count == b.Count && Enumerable.Range(0, a.Count).All(i => Same(a[i], b[i]));
    }

    private static bool Meets(Rect2 a, Rect2 b) =>
        a.MinX <= b.MaxX + Epsilon && b.MinX <= a.MaxX + Epsilon && a.MinY <= b.MaxY + Epsilon && b.MinY <= a.MaxY + Epsilon;

    private static bool LiesOn(IReadOnlyList<Point2> path, IReadOnlyList<Point2> other)
    {
        for (var i = 0; i + 1 < path.Count; i++)
        {
            for (var j = 0; j + 1 < other.Count; j++)
            {
                var (overlap, touches, _) = Meet(path, i, other, j);
                if (touches || overlap > Epsilon)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>What lies around one wire: the runs of the others, sorted by the line they are on, so a run is only held against those it can meet.</summary>
    private sealed class Surroundings
    {
        private readonly List<Rect2> _bodies;
        private readonly Runs _flat;
        private readonly Runs _upright;

        public Surroundings(List<IReadOnlyList<Point2>> wires, List<Rect2> bodies)
        {
            _bodies = bodies;
            var (flat, upright) = (new List<Run>(), new List<Run>());
            foreach (var wire in wires)
            {
                for (var i = 0; i + 1 < wire.Count; i++)
                {
                    // A slanted run of a wire shaped by hand is on no line and keeps nothing away.
                    if (Math.Abs(wire[i].Y - wire[i + 1].Y) < Epsilon)
                    {
                        flat.Add(new Run(wire, i, wire[i].Y));
                    }
                    else if (Math.Abs(wire[i].X - wire[i + 1].X) < Epsilon)
                    {
                        upright.Add(new Run(wire, i, wire[i].X));
                    }
                }
            }

            (_flat, _upright) = (new Runs(flat), new Runs(upright));
        }

        /// <summary>The cost of a path; one that is already worse than <paramref name="most"/> is not counted to the end.</summary>
        public Cost CostOf(IReadOnlyList<Point2> path, double moved, Cost most)
        {
            var through = 0;
            foreach (var body in _bodies)
            {
                for (var i = 0; i + 1 < path.Count; i++)
                {
                    through += RunsThrough(path, i, body) ? 1 : 0;
                }
            }

            if (through > most.Bodies)
            {
                return Cost.Worst;
            }

            var (on, crossings) = (0.0, 0);
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var (from, to) = (path[i], path[i + 1]);
                var isFlat = Math.Abs(from.Y - to.Y) < Epsilon;
                var (line, low, high) = isFlat ? (from.Y, Math.Min(from.X, to.X), Math.Max(from.X, to.X)) : (from.X, Math.Min(from.Y, to.Y), Math.Max(from.Y, to.Y));
                Count(isFlat ? _flat : _upright, line, line, path, i, ref on, ref crossings);
                if (through == most.Bodies && on > most.On + Epsilon)
                {
                    return Cost.Worst;
                }

                Count(isFlat ? _upright : _flat, low, high, path, i, ref on, ref crossings);
            }

            return new Cost(through, on, crossings, moved);
        }

        private static void Count(Runs runs, double low, double high, IReadOnlyList<Point2> path, int run, ref double on, ref int crossings)
        {
            for (var k = runs.FirstFrom(low - Epsilon); k < runs.Count && runs[k].Line <= high + Epsilon; k++)
            {
                var (overlap, touches, crosses) = Meet(path, run, runs[k].Wire, runs[k].Index);
                on += overlap + (touches ? TouchMm : 0);
                crossings += crosses ? 1 : 0;
            }
        }

        /// <summary>Whether a run meets a symbol, its edge and the tips of its pins included; a stub touches its own symbol and does not count.</summary>
        private static bool RunsThrough(IReadOnlyList<Point2> path, int run, Rect2 body)
        {
            var (from, to) = (path[run], path[run + 1]);
            if (run == 0)
            {
                from = PastStub(from, to);
            }

            if (run == path.Count - 2)
            {
                to = PastStub(to, from);
            }

            return Meets(Rect2.FromCorners(from, to), body);
        }

        private static Point2 PastStub(Point2 end, Point2 next) => new(
            end.X + (Math.Sign(next.X - end.X) * Math.Min(WireRouter.StubMm, Math.Abs(next.X - end.X))),
            end.Y + (Math.Sign(next.Y - end.Y) * Math.Min(WireRouter.StubMm, Math.Abs(next.Y - end.Y))));
    }

    private readonly record struct Run(IReadOnlyList<Point2> Wire, int Index, double Line);

    private sealed class Runs
    {
        private readonly List<Run> _runs;

        public Runs(List<Run> runs)
        {
            _runs = runs;
            _runs.Sort((a, b) => a.Line.CompareTo(b.Line));
        }

        public int Count => _runs.Count;

        public Run this[int index] => _runs[index];

        /// <summary>The first run on <paramref name="line"/> or past it.</summary>
        public int FirstFrom(double line)
        {
            var (low, high) = (0, _runs.Count);
            while (low < high)
            {
                var middle = (low + high) / 2;
                (low, high) = _runs[middle].Line < line ? (middle + 1, high) : (low, middle);
            }

            return low;
        }
    }
}
