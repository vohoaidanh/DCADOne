// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>What moves with a selection, and how that looks before it is released (SE-03).</summary>
public static class SheetMove
{
    /// <summary>Whether this kind of item moves by itself. A wire does not: its shape follows its ends until it can be reshaped (U3.4).</summary>
    public static bool IsMovable(EntityRef item) => item.Kind is EntityKind.Symbol or EntityKind.Label or EntityKind.Text or EntityKind.SheetGraphic or EntityKind.WireGraphic;

    /// <summary>The items a move of <paramref name="selected"/> changes: what it holds that moves by itself, and the
    /// wire drawings whose every pin end is on a moved symbol, which keep their shape.</summary>
    public static IReadOnlySet<EntityRef> Targets(Sheet sheet, IEnumerable<EntityRef> selected)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(selected);
        var targets = selected.Where(item => IsMovable(item) && IsOn(sheet, item) && !IsLocked(sheet, item)).ToHashSet();
        var symbols = targets.Where(t => t.Kind == EntityKind.Symbol).Select(t => new SymbolInstanceId(t.Id)).ToHashSet();
        if (symbols.Count > 0)
        {
            targets.UnionWith(sheet.WireGraphics.Values.Where(g => FollowsWhole(g, symbols)).Select(g => EntityRef.Of(g.Id)));
        }

        return targets;
    }

    /// <summary>The move drawn at <paramref name="delta"/>: nothing here touches the document.</summary>
    /// <param name="scene">The page as it is drawn now.</param>
    /// <param name="sheet">The page.</param>
    /// <param name="moved">What moves (<see cref="Targets"/>).</param>
    /// <param name="delta">How far.</param>
    /// <param name="keepApart">The project keeps automatic wires apart (<see cref="DrawingSettings.KeepWiresApart"/>).</param>
    public static MoveGhost Preview(Scene scene, Sheet sheet, IReadOnlySet<EntityRef> moved, Point2 delta, bool keepApart = false)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(moved);
        var symbols = new List<GhostSymbol>();
        var wires = new Dictionary<WireGraphicId, SpreadWire>();
        var boxes = new List<Rect2>();
        foreach (var item in scene.Items)
        {
            switch (item)
            {
                case SymbolRefRenderItem symbol when moved.Contains(symbol.Owner):
                    symbols.Add(new GhostSymbol(symbol.Symbol, symbol.Position + delta, symbol.Rotation, symbol.Mirrored));
                    break;
                case WireRenderItem { Graphic: { } id } wire when sheet.WireGraphics.TryGetValue(id, out var graphic):
                    if (Follow(wire, graphic, moved, delta) is { } followed)
                    {
                        var isAuto = followed.WentAuto || graphic.Routing == WireRouting.Auto;
                        wires[id] = new SpreadWire(followed.Points, wire.StartLeaving, wire.EndLeaving, Moves: isAuto && keepApart);
                    }

                    break;
                case not SymbolRefRenderItem when item.Owner.Kind != EntityKind.Symbol && moved.Contains(item.Owner):
                    var b = item.Bounds;
                    boxes.Add(new Rect2(b.MinX + delta.X, b.MinY + delta.Y, b.MaxX + delta.X, b.MaxY + delta.Y));
                    break;
            }
        }

        var paths = WirePreview.Changed(scene, sheet, wires, owner => moved.Contains(owner) ? delta : Point2.Origin);
        return new MoveGhost(symbols, [.. paths.Values], boxes);
    }

    /// <summary>
    /// The command of the move at <paramref name="delta"/>, one undo step (WR-08): the items, and any Manual wire with one end
    /// moved, which keeps its shape or, when it cannot, goes back to automatic routing. An Auto wire has nothing to rewrite.
    /// </summary>
    public static SheetMoveResult Move(Scene scene, Sheet sheet, IReadOnlySet<EntityRef> moved, Point2 delta)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(moved);
        var move = new MoveSheetItems(sheet.Id, ValueList.From(moved), delta);
        var commands = new List<IDocumentCommand> { move };
        var wentAuto = 0;
        foreach (var wire in scene.Items.OfType<WireRenderItem>())
        {
            if (wire.Graphic is not { } id || !sheet.WireGraphics.TryGetValue(id, out var graphic) || graphic.Routing != WireRouting.Manual
                || Follow(wire, graphic, moved, delta) is not { Rigid: false } followed)
            {
                continue;
            }

            wentAuto += followed.WentAuto ? 1 : 0;
            var whole = moved.Contains(EntityRef.Of(id));
            commands.Add(new UpdateWireGraphic(sheet.Id, graphic with
            {
                Start = whole ? Shifted(graphic.Start, delta) : graphic.Start,
                End = whole ? Shifted(graphic.End, delta) : graphic.End,
                Routing = followed.WentAuto ? WireRouting.Auto : WireRouting.Manual,
                Vertices = followed.WentAuto ? [] : ValueList.From(followed.Points.Skip(1).Take(followed.Points.Count - 2)),
            }));
        }

        return new SheetMoveResult(commands.Count == 1 ? move : new Transaction(move.Description, commands), wentAuto);
    }

    /// <summary>A tool's release: the command, and how many wires it takes back to Auto, for the host to say once it has run.</summary>
    internal static void Emit(ToolContext context, IReadOnlySet<EntityRef> moved, Point2 delta)
    {
        if (context.Document.Sheets.TryGetValue(context.SheetId, out var sheet))
        {
            var move = Move(context.Scene, sheet, moved, delta);
            context.Commands.Add(move.Command);
            context.WiresWentAuto += move.WentAuto;
        }
    }

    /// <summary>A locked symbol (SE-16) stays where it is.</summary>
    private static bool IsLocked(Sheet sheet, EntityRef item) =>
        item.Kind == EntityKind.Symbol && sheet.Symbols.TryGetValue(new SymbolInstanceId(item.Id), out var symbol) && SymbolLock.IsLocked(symbol);

    private static GraphicAnchor Shifted(GraphicAnchor anchor, Point2 delta) =>
        anchor is OffSheetAnchor offSheet ? offSheet with { Position = offSheet.Position + delta } : anchor;

    /// <summary>How a drawing runs after the move; null when the move does not touch it. An Auto wire is routed again. A Manual one
    /// goes along whole with both ends moved, and with one keeps its profile if it can (WR-04).</summary>
    private static FollowedWire? Follow(WireRenderItem wire, WireGraphic graphic, IReadOnlySet<EntityRef> moved, Point2 delta)
    {
        var whole = moved.Contains(EntityRef.Of(graphic.Id));
        var start = EndMoves(graphic.Start, whole, moved);
        var end = EndMoves(graphic.End, whole, moved);
        if (!start && !end)
        {
            // Held by itself with its pin ends left behind: the command still moves a Manual drawing's vertices.
            return whole && graphic.Routing == WireRouting.Manual
                ? new FollowedWire([wire.Points[0], .. graphic.Vertices.Select(v => v + delta), wire.Points[^1]], Rigid: true, WentAuto: false)
                : null;
        }

        var newStart = start ? wire.Points[0] + delta : wire.Points[0];
        var newEnd = end ? wire.Points[^1] + delta : wire.Points[^1];
        if (graphic.Routing == WireRouting.Auto)
        {
            return new FollowedWire(WireRouter.Route(newStart, wire.StartLeaving, newEnd, wire.EndLeaving), Rigid: false, WentAuto: false);
        }

        if (start && end)
        {
            return new FollowedWire([.. wire.Points.Select(p => p + delta)], Rigid: true, WentAuto: false);
        }

        return ManualProfile.Follow(wire.Points, newStart, newEnd) is { } kept
            ? new FollowedWire(kept, Rigid: false, WentAuto: false)
            : new FollowedWire(WireRouter.Route(newStart, wire.StartLeaving, newEnd, wire.EndLeaving), Rigid: false, WentAuto: true);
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
        EntityKind.SheetGraphic => sheet.Graphics.ContainsKey(new SheetGraphicId(item.Id)),
        EntityKind.WireGraphic => sheet.WireGraphics.ContainsKey(new WireGraphicId(item.Id)),
        _ => false,
    };
}

/// <summary>What releasing a move writes: <paramref name="Command"/> is one undo step, and <paramref name="WentAuto"/> wires lost their profile to it.</summary>
public sealed record SheetMoveResult(IDocumentCommand Command, int WentAuto);

internal sealed record FollowedWire(IReadOnlyList<Point2> Points, bool Rigid, bool WentAuto);
