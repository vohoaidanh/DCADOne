// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>What moves with a selection, and how that looks before it is released (SE-03).</summary>
public static class SheetMove
{
    /// <summary>Whether this kind of item moves by itself. A wire does not: its shape follows its ends until it can be reshaped (U3.4).</summary>
    public static bool IsMovable(EntityRef item) => item.Kind is EntityKind.Symbol or EntityKind.Label or EntityKind.Text or EntityKind.WireGraphic;

    /// <summary>The items a move of <paramref name="selected"/> changes: what it holds that moves by itself, and the
    /// wire drawings whose every pin end is on a moved symbol, which keep their shape.</summary>
    public static IReadOnlySet<EntityRef> Targets(Sheet sheet, IEnumerable<EntityRef> selected)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(selected);
        var targets = selected.Where(item => IsMovable(item) && IsOn(sheet, item)).ToHashSet();
        var symbols = targets.Where(t => t.Kind == EntityKind.Symbol).Select(t => new SymbolInstanceId(t.Id)).ToHashSet();
        if (symbols.Count > 0)
        {
            targets.UnionWith(sheet.WireGraphics.Values.Where(g => FollowsWhole(g, symbols)).Select(g => EntityRef.Of(g.Id)));
        }

        return targets;
    }

    /// <summary>The move drawn at <paramref name="delta"/>: nothing here touches the document.</summary>
    public static MoveGhost Preview(Scene scene, Sheet sheet, IReadOnlySet<EntityRef> moved, Point2 delta)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(moved);
        var symbols = new List<GhostSymbol>();
        var wires = new List<IReadOnlyList<Point2>>();
        var boxes = new List<Rect2>();
        foreach (var item in scene.Items)
        {
            switch (item)
            {
                case SymbolRefRenderItem symbol when moved.Contains(symbol.Owner):
                    symbols.Add(new GhostSymbol(symbol.Symbol, symbol.Position + delta, symbol.Rotation, symbol.Mirrored));
                    break;
                case WireRenderItem { Graphic: { } id } wire when sheet.WireGraphics.TryGetValue(id, out var graphic):
                    if (MovedWire(wire, graphic, moved, delta) is { } points)
                    {
                        wires.Add(points);
                    }

                    break;
                case not SymbolRefRenderItem when item.Owner.Kind != EntityKind.Symbol && moved.Contains(item.Owner):
                    var b = item.Bounds;
                    boxes.Add(new Rect2(b.MinX + delta.X, b.MinY + delta.Y, b.MaxX + delta.X, b.MaxY + delta.Y));
                    break;
            }
        }

        return new MoveGhost(symbols, wires, boxes);
    }

    private static List<Point2>? MovedWire(WireRenderItem wire, WireGraphic graphic, IReadOnlySet<EntityRef> moved, Point2 delta)
    {
        var whole = moved.Contains(EntityRef.Of(graphic.Id));
        var start = EndMoves(graphic.Start, whole, moved);
        var end = EndMoves(graphic.End, whole, moved);
        if (!whole && !start && !end)
        {
            return null;
        }

        var points = wire.Points.ToList();
        for (var i = 0; i < points.Count; i++)
        {
            if (i == 0 ? start : i == points.Count - 1 ? end : whole)
            {
                points[i] += delta;
            }
        }

        return points;
    }

    /// <summary>As the command does it: a pin end stays on its symbol, even when the drawing itself moves.</summary>
    private static bool EndMoves(GraphicAnchor anchor, bool whole, IReadOnlySet<EntityRef> moved) => anchor switch
    {
        PinGraphicAnchor pin => moved.Contains(EntityRef.Of(pin.Symbol)),
        OffSheetAnchor => whole,
        _ => false,
    };

    private static bool FollowsWhole(WireGraphic graphic, HashSet<SymbolInstanceId> symbols)
    {
        var (start, end) = (graphic.Start as PinGraphicAnchor, graphic.End as PinGraphicAnchor);
        return (start is not null || end is not null)
            && (start is null || symbols.Contains(start.Symbol))
            && (end is null || symbols.Contains(end.Symbol));
    }

    private static bool IsOn(Sheet sheet, EntityRef item) => item.Kind switch
    {
        EntityKind.Symbol => sheet.Symbols.ContainsKey(new SymbolInstanceId(item.Id)),
        EntityKind.Label => sheet.Labels.ContainsKey(new SignalLabelId(item.Id)),
        EntityKind.Text => sheet.Texts.ContainsKey(new TextNoteId(item.Id)),
        EntityKind.WireGraphic => sheet.WireGraphics.ContainsKey(new WireGraphicId(item.Id)),
        _ => false,
    };
}
