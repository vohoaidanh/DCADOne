// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>CR-47: where a wire a tool is drawing or moving will lie once the page is drawn again, so nothing jumps on release.</summary>
internal static class WirePreview
{
    /// <summary>The path of a wire not drawn yet: the wires already there keep their place.</summary>
    public static IReadOnlyList<Point2> New(ToolContext context, SpreadWire wire) =>
        context.Document.Settings.Drawing.KeepWiresApart
            ? WireSpreader.Beside(wire, [.. context.Scene.Items.OfType<WireRenderItem>().Select(w => w.Points)], Bodies(context.Scene, null))
            : wire.Points;

    /// <summary>The paths of the <paramref name="changed"/> drawings of a page, each in its turn among the others.</summary>
    /// <param name="scene">The page as it is drawn now.</param>
    /// <param name="sheet">The page.</param>
    /// <param name="changed">The drawings that change, as the router would draw them.</param>
    /// <param name="shift">How far a symbol goes with the change; null when none moves.</param>
    public static IReadOnlyDictionary<WireGraphicId, IReadOnlyList<Point2>> Changed(
        Scene scene,
        Sheet sheet,
        IReadOnlyDictionary<WireGraphicId, SpreadWire> changed,
        Func<EntityRef, Point2>? shift)
    {
        if (!changed.Values.Any(w => w.Moves))
        {
            return changed.ToDictionary(c => c.Key, c => c.Value.Points);
        }

        var ids = new List<WireGraphicId>();
        var wires = new List<SpreadWire>();
        foreach (var wire in scene.Items.OfType<WireRenderItem>())
        {
            if (wire.Graphic is { } id && sheet.WireGraphics.TryGetValue(id, out var graphic))
            {
                ids.Add(id);
                wires.Add(changed.TryGetValue(id, out var now) ? now
                    : graphic.Routing == WireRouting.Auto ? Routed(wire.Points[0], wire.StartLeaving, wire.Points[^1], wire.EndLeaving)
                    : new SpreadWire(wire.Points, wire.StartLeaving, wire.EndLeaving, Moves: false));
            }
        }

        return ids.Zip(WireSpreader.Spread(wires, Bodies(scene, shift)))
            .Where(p => changed.ContainsKey(p.First))
            .ToDictionary(p => p.First, p => p.Second);
    }

    public static SpreadWire Routed(Point2 from, Direction leaving, Point2 to, Direction leavingTo) =>
        new(WireRouter.Route(from, leaving, to, leavingTo), leaving, leavingTo, Moves: true);

    private static List<Rect2> Bodies(Scene scene, Func<EntityRef, Point2>? shift) =>
        [.. scene.Items.OfType<SymbolRefRenderItem>().Select(s => shift is null ? s.Bounds : Moved(s.Bounds, shift(s.Owner)))];

    private static Rect2 Moved(Rect2 box, Point2 by) => new(box.MinX + by.X, box.MinY + by.Y, box.MaxX + by.X, box.MaxY + by.Y);
}
