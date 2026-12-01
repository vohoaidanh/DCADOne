// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Interaction;

public enum SnapKind
{
    Pin,

    /// <summary>A wire's end or vertex.</summary>
    Endpoint,

    /// <summary>On a wire: the foot of the perpendicular from the pointer, for a splice or a branch.</summary>
    OnSegment,
    Grid,

    /// <summary>Free drawing (ADR 0022): the middle of an edge or an arc.</summary>
    Middle,

    /// <summary>Free drawing: the centre of a circle, an ellipse, an arc or a rectangle.</summary>
    Centre,

    /// <summary>Free drawing: where two straight edges cross.</summary>
    Intersection,
}

/// <param name="Pin">For <see cref="SnapKind.Pin"/>: which pin of the symbol <paramref name="Owner"/> names.</param>
public readonly record struct SnapResult(Point2 WorldPoint, SnapKind Kind, EntityRef? Owner, LocalPinRef? Pin = null)
{
    /// <summary>The mark of a drawing kit's object snap (an end and a host's border point both look like an end).</summary>
    public static SnapResult? Of(Dcad.Drawing.ObjectSnapPoint? point) => point is { } p
        ? new SnapResult(p.At, p.Kind switch
        {
            Dcad.Drawing.ObjectSnapKind.Middle => SnapKind.Middle,
            Dcad.Drawing.ObjectSnapKind.Centre => SnapKind.Centre,
            Dcad.Drawing.ObjectSnapKind.Intersection => SnapKind.Intersection,
            _ => SnapKind.Endpoint,
        }, null)
        : null;
}

/// <summary>
/// Pin, wire end or vertex, on a wire and grid snapping, in that priority order (docs/ui CV-05).
/// Grid always succeeds when enabled (it is the fallback); the object snaps only within
/// <see cref="ToleranceScreenPx"/> of the pointer. <see cref="SnapToGrid"/> and <see cref="SnapToObjects"/>
/// are the status bar's GRID (F7) and SNAP (F3) toggles (docs/07-ui-ux.md section 5); with nothing to snap
/// to, <see cref="Snap"/> returns null and tools use the raw pointer position. Uses the scene's
/// <see cref="SpatialIndex{T}"/> for candidates. See docs/03-architecture.md section 4.
/// </summary>
public sealed class SnapEngine
{
    public double GridSpacingMm { get; init; } = 2.5;

    public double ToleranceScreenPx { get; init; } = 8;

    public bool SnapToGrid { get; init; } = true;

    /// <summary>Pin, wire end, vertex and on-wire snapping.</summary>
    public bool SnapToObjects { get; init; } = true;

    /// <summary>ST-04: pins attract the pointer (with <see cref="SnapToObjects"/>).</summary>
    public bool SnapToPins { get; init; } = true;

    /// <summary>ST-04: a wire's ends and vertices attract the pointer.</summary>
    public bool SnapToEndpoints { get; init; } = true;

    /// <summary>ST-04: the pointer lands on a wire it is near.</summary>
    public bool SnapToSegments { get; init; } = true;

    public SnapResult? Snap(Point2 worldPoint, Viewport viewport, Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (!SnapToObjects)
        {
            return SnapToGrid ? GridSnap(worldPoint) : null;
        }

        var toleranceWorld = ToleranceScreenPx / viewport.Zoom;
        var queryRect = new Rect2(
            worldPoint.X - toleranceWorld, worldPoint.Y - toleranceWorld,
            worldPoint.X + toleranceWorld, worldPoint.Y + toleranceWorld);

        SnapResult? best = null;
        var bestDistance = double.PositiveInfinity;

        void Consider(Point2 candidate, SnapKind kind, EntityRef? owner, LocalPinRef? pin = null)
        {
            var distance = Distance(candidate, worldPoint);
            if (distance > toleranceWorld)
            {
                return;
            }

            if (best is { } current && (current.Kind < kind || (current.Kind == kind && bestDistance <= distance)))
            {
                return;
            }

            best = new SnapResult(candidate, kind, owner, pin);
            bestDistance = distance;
        }

        foreach (var item in scene.Index.Query(queryRect))
        {
            switch (item)
            {
                case PinMarkerRenderItem pin when SnapToPins:
                    Consider(pin.Position, SnapKind.Pin, pin.Owner, pin.Pin);
                    break;
                case WireRenderItem wire when wire.Points.Count > 0:
                    for (var i = 0; i < wire.Points.Count; i++)
                    {
                        if (SnapToEndpoints)
                        {
                            Consider(wire.Points[i], SnapKind.Endpoint, wire.Owner);
                        }

                        if (SnapToSegments && i + 1 < wire.Points.Count)
                        {
                            Consider(OnWire(worldPoint, wire.Points[i], wire.Points[i + 1]), SnapKind.OnSegment, wire.Owner);
                        }
                    }

                    break;
            }
        }

        if (best is { } found)
        {
            return found;
        }

        return SnapToGrid ? GridSnap(worldPoint) : null;
    }

    /// <summary>The grid alone, for a symbol being placed: pins do not attract it (SY-17).</summary>
    public SnapResult? SnapToGridOnly(Point2 worldPoint) => SnapToGrid ? GridSnap(worldPoint) : null;

    private SnapResult GridSnap(Point2 worldPoint) =>
        new(
            new Point2(Math.Round(worldPoint.X / GridSpacingMm) * GridSpacingMm, Math.Round(worldPoint.Y / GridSpacingMm) * GridSpacingMm),
            SnapKind.Grid,
            null);

    /// <summary>Where the pointer lands on a wire: its perpendicular foot. With the grid on, a straight run keeps to the grid
    /// along its length, so what is placed near a wire stays on the grid too.</summary>
    private Point2 OnWire(Point2 point, Point2 start, Point2 end)
    {
        var foot = Foot(point, start, end);
        if (!SnapToGrid)
        {
            return foot;
        }

        var x = Math.Round(foot.X / GridSpacingMm) * GridSpacingMm;
        var y = Math.Round(foot.Y / GridSpacingMm) * GridSpacingMm;
        if (start.Y == end.Y && x >= Math.Min(start.X, end.X) && x <= Math.Max(start.X, end.X))
        {
            return new Point2(x, foot.Y);
        }

        return start.X == end.X && y >= Math.Min(start.Y, end.Y) && y <= Math.Max(start.Y, end.Y) ? new Point2(foot.X, y) : foot;
    }

    /// <summary>The point of the segment closest to <paramref name="point"/>.</summary>
    private static Point2 Foot(Point2 point, Point2 start, Point2 end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = dx * dx + dy * dy;
        if (length == 0)
        {
            return start;
        }

        var along = Math.Clamp(((point.X - start.X) * dx + (point.Y - start.Y) * dy) / length, 0, 1);
        return new Point2(start.X + along * dx, start.Y + along * dy);
    }

    private static double Distance(Point2 a, Point2 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
