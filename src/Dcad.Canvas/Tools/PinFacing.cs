// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>A pin of a symbol in hand or just placed: which pin, where, and which way a wire leaves it.</summary>
public readonly record struct FacingPin(LocalPinRef Pin, Point2 Position, Direction Leaving);

/// <summary>A pin in hand and the free pin of another symbol it faces (DP-05).</summary>
public readonly record struct FacingPair(FacingPin From, PinMarkerRenderItem To);

/// <summary>Two pins of one symbol on one straight segment of a wire drawing (DP-04).</summary>
public readonly record struct WireCut(WireRenderItem Wire, int Segment, LocalPinRef NearStart, LocalPinRef NearEnd);

/// <summary>
/// Geometry of S7 DP-04 / DP-05 on a page's scene, pure: the pins of a ghost, the free pins they face, and a wire a
/// symbol's two pins sit on. Connections are made by explicit commands afterwards (ADR 0001); nothing here infers one.
/// </summary>
public static class PinFacing
{
    /// <summary>DP-05: a partner is at most this far (mm).</summary>
    public const double MaxDistanceMm = 50;

    private const double Epsilon = 1e-6;

    /// <summary>The pins of a symbol in hand, where it would land.</summary>
    public static IReadOnlyList<FacingPin> PinsOf(GhostSymbol ghost)
    {
        ArgumentNullException.ThrowIfNull(ghost);
        return [.. ghost.Symbol.PinAnchors.Select(a =>
        {
            Point2 Turn(Point2 v) => (ghost.Mirrored ? new Point2(-v.X, v.Y) : v).Rotate(ghost.Rotation);
            return new FacingPin(a.Pin, Turn(a.Position) + ghost.Position, WireRouter.Toward(Point2.Origin, Turn(WireRouter.Vector(a.Outward))));
        })];
    }

    /// <summary>The pins of a placed symbol, from the scene.</summary>
    public static IReadOnlyList<FacingPin> PinsOf(Scene scene, SymbolInstanceId symbol)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return [.. scene.ItemsOf(EntityRef.Of(symbol)).OfType<PinMarkerRenderItem>().Select(m => new FacingPin(m.Pin, m.Position, m.Direction))];
    }

    /// <summary>
    /// DP-05: each of <paramref name="pins"/> with the free pin it faces - a pin of another symbol on the same row or
    /// column, ahead of it, leaving the opposite way, at most <see cref="MaxDistanceMm"/> away, with no symbol body and
    /// no other pin between. A pin with no partner, or one already wired (<paramref name="taken"/>), has none; a target
    /// is taken once.
    /// </summary>
    /// <param name="self">The symbol the pins belong to once placed (its own pins and body are not obstacles), or null.</param>
    public static IReadOnlyList<FacingPair> Partners(Scene scene, IReadOnlyList<FacingPin> pins, EntityRef? self = null, Func<LocalPinRef, bool>? taken = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(pins);
        var pairs = new List<FacingPair>();
        var used = new HashSet<PinMarkerRenderItem>();
        foreach (var pin in pins)
        {
            if (taken?.Invoke(pin.Pin) == true)
            {
                continue;
            }

            var ahead = WireRouter.Vector(pin.Leaving);
            var reach = new Rect2(
                Math.Min(pin.Position.X, pin.Position.X + (ahead.X * MaxDistanceMm)), Math.Min(pin.Position.Y, pin.Position.Y + (ahead.Y * MaxDistanceMm)),
                Math.Max(pin.Position.X, pin.Position.X + (ahead.X * MaxDistanceMm)), Math.Max(pin.Position.Y, pin.Position.Y + (ahead.Y * MaxDistanceMm)));
            var candidates = scene.Index.Query(reach).ToList();
            var best = candidates.OfType<PinMarkerRenderItem>()
                .Where(m => !m.Connected && m.Owner != self && !used.Contains(m) && Opposite(m.Direction, pin.Leaving) && Ahead(pin, m.Position) is > Epsilon and <= MaxDistanceMm)
                .OrderBy(m => Ahead(pin, m.Position))
                .FirstOrDefault();
            if (best is null || Blocked(candidates, pin, best, self))
            {
                continue;
            }

            used.Add(best);
            pairs.Add(new FacingPair(pin, best));
        }

        return pairs;
    }

    /// <summary>
    /// DP-04: the wire drawing two pins of <paramref name="symbol"/> both sit on, on one straight segment and between its
    /// ends, with the pin nearer the drawing's start first; null when there is none (a symbol with one pin on a wire is
    /// a splice's job).
    /// </summary>
    public static WireCut? WireUnder(Scene scene, SymbolInstanceId symbol)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var pins = PinsOf(scene, symbol);
        if (pins.Count < 2)
        {
            return null;
        }

        var near = new Rect2(pins.Min(p => p.Position.X), pins.Min(p => p.Position.Y), pins.Max(p => p.Position.X), pins.Max(p => p.Position.Y));
        foreach (var wire in scene.Index.Query(near).OfType<WireRenderItem>())
        {
            for (var i = 0; i + 1 < wire.Points.Count; i++)
            {
                var (a, b) = (wire.Points[i], wire.Points[i + 1]);
                var on = pins.Where(p => Inside(p.Position, a, b)).OrderBy(p => Distance(a, p.Position)).ToList();
                if (on.Count == 2)
                {
                    return new WireCut(wire, i, on[0].Pin, on[1].Pin);
                }
            }
        }

        return null;
    }

    private static bool Opposite(Direction a, Direction b) =>
        (a, b) is (Direction.Left, Direction.Right) or (Direction.Right, Direction.Left) or (Direction.Up, Direction.Down) or (Direction.Down, Direction.Up);

    /// <summary>How far ahead of <paramref name="pin"/> the point is along its way out, when it is on that line; else -1.</summary>
    private static double Ahead(FacingPin pin, Point2 point)
    {
        var v = WireRouter.Vector(pin.Leaving);
        var d = point - pin.Position;
        var across = Math.Abs((d.X * v.Y) - (d.Y * v.X));
        return across > Epsilon ? -1 : (d.X * v.X) + (d.Y * v.Y);
    }

    private static bool Blocked(List<RenderItem> candidates, FacingPin pin, PinMarkerRenderItem target, EntityRef? self)
    {
        var distance = Ahead(pin, target.Position);
        foreach (var item in candidates)
        {
            switch (item)
            {
                case PinMarkerRenderItem other when !ReferenceEquals(other, target) && Ahead(pin, other.Position) is var at && at > Epsilon && at < distance - Epsilon:
                    return true;
                case SymbolRefRenderItem body when body.Owner != self && body.Owner != target.Owner && Crosses(body.Bounds, pin.Position, target.Position):
                    return true;
            }
        }

        return false;
    }

    // The open run between two points on one row or column passes through the inside of the box.
    private static bool Crosses(Rect2 box, Point2 from, Point2 to)
    {
        var shrunk = new Rect2(box.MinX + Epsilon, box.MinY + Epsilon, box.MaxX - Epsilon, box.MaxY - Epsilon);
        var run = Rect2.FromCorners(from, to);
        return shrunk.MinX <= shrunk.MaxX && shrunk.MinY <= shrunk.MaxY && run.Intersects(shrunk);
    }

    // On the segment a-b (horizontal or vertical) and not at either end.
    private static bool Inside(Point2 p, Point2 a, Point2 b)
    {
        if (Math.Abs(a.Y - b.Y) < Epsilon)
        {
            return Math.Abs(p.Y - a.Y) < Epsilon && p.X > Math.Min(a.X, b.X) + Epsilon && p.X < Math.Max(a.X, b.X) - Epsilon;
        }

        return Math.Abs(a.X - b.X) < Epsilon && Math.Abs(p.X - a.X) < Epsilon && p.Y > Math.Min(a.Y, b.Y) + Epsilon && p.Y < Math.Max(a.Y, b.Y) - Epsilon;
    }

    private static double Distance(Point2 a, Point2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
}
