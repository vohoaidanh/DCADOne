// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;

namespace Dcad.Canvas.Interaction;

public enum SnapKind
{
    Pin,
    Endpoint,
    Midpoint,
    Grid,
}

public readonly record struct SnapResult(Point2 WorldPoint, SnapKind Kind, RenderOwner? Owner);

/// <summary>
/// Grid, pin, endpoint and midpoint snapping, in priority order (pin &gt; endpoint &gt; midpoint &gt; grid).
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

    /// <summary>Pin, wire endpoint and wire midpoint snapping.</summary>
    public bool SnapToObjects { get; init; } = true;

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

        void Consider(Point2 candidate, SnapKind kind, RenderOwner? owner)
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

            best = new SnapResult(candidate, kind, owner);
            bestDistance = distance;
        }

        foreach (var item in scene.Index.Query(queryRect))
        {
            switch (item)
            {
                case PinMarkerRenderItem pin:
                    Consider(pin.Position, SnapKind.Pin, pin.Owner);
                    break;
                case WireRenderItem wire when wire.Points.Count > 0:
                    Consider(wire.Points[0], SnapKind.Endpoint, wire.Owner);
                    Consider(wire.Points[^1], SnapKind.Endpoint, wire.Owner);
                    for (var i = 0; i < wire.Points.Count - 1; i++)
                    {
                        var mid = new Point2((wire.Points[i].X + wire.Points[i + 1].X) / 2, (wire.Points[i].Y + wire.Points[i + 1].Y) / 2);
                        Consider(mid, SnapKind.Midpoint, wire.Owner);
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

    private SnapResult GridSnap(Point2 worldPoint) =>
        new(
            new Point2(Math.Round(worldPoint.X / GridSpacingMm) * GridSpacingMm, Math.Round(worldPoint.Y / GridSpacingMm) * GridSpacingMm),
            SnapKind.Grid,
            null);

    private static double Distance(Point2 a, Point2 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
