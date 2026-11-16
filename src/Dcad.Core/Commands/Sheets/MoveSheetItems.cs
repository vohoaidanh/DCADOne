// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// Moves a mixed selection as one step (CMD-MOVEITEMS): symbols, labels, texts, and a wire drawing's vertices and
/// off-sheet ends. A drawing's pin ends come from their symbols, so they follow without being listed.
/// </summary>
public sealed record MoveSheetItems(SheetId SheetId, ValueList<EntityRef> Items, Point2 Delta) : DocumentCommand
{
    public override string Description
    {
        get
        {
            // The wire drawings that follow a moved symbol are not what the user moved.
            var listed = Items.Distinct().ToList();
            var items = listed.Where(i => i.Kind != EntityKind.WireGraphic).ToList();
            items = items.Count > 0 ? items : listed;
            if (items.Count == 0 || items.Any(i => i.Kind != items[0].Kind))
            {
                return $"Move {items.Count} items";
            }

            var noun = items[0].Kind switch
            {
                EntityKind.Symbol => "symbol",
                EntityKind.Label => "label",
                EntityKind.Text => "text",
                EntityKind.SheetGraphic => "graphic",
                _ => "item",
            };
            return items.Count == 1 ? $"Move {noun}" : $"Move {items.Count} {noun}s";
        }
    }

    /// <summary>"MoveSheetItems.symbol" (several) or "MoveSheetItems.symbol.One"; mixed kinds are "MoveSheetItems".</summary>
    public override string DescriptionKey
    {
        get
        {
            var (items, kind) = Moved();
            return kind is null ? "MoveSheetItems" : $"MoveSheetItems.{kind}{(items.Count == 1 ? ".One" : string.Empty)}";
        }
    }

    public override IReadOnlyList<string> DescriptionArguments => [$"{Moved().Items.Count}"];

    // What the user moved (not the wire drawings that follow a symbol) and its one kind, else null.
    private (List<EntityRef> Items, string? Kind) Moved()
    {
        var listed = Items.Distinct().ToList();
        var items = listed.Where(i => i.Kind != EntityKind.WireGraphic).ToList();
        items = items.Count > 0 ? items : listed;
        var kind = items.Count == 0 || items.Any(i => i.Kind != items[0].Kind) ? null
            : items[0].Kind is EntityKind.Symbol or EntityKind.Label or EntityKind.Text or EntityKind.SheetGraphic ? items[0].Kind : "item";
        return (items, kind);
    }

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        ArgumentNullException.ThrowIfNull(Items);
        var moved = sheet;
        foreach (var item in Items.Distinct())
        {
            switch (item.Kind)
            {
                case EntityKind.Symbol:
                    var symbol = new SymbolInstanceId(item.Id);
                    if (!moved.Symbols.ContainsKey(symbol))
                    {
                        return CommandErrors.NotFound("Symbol", symbol);
                    }

                    moved = moved with { Symbols = moved.Symbols.Update(symbol, s => s with { Position = s.Position + Delta }) };
                    break;
                case EntityKind.Label:
                    var label = new SignalLabelId(item.Id);
                    if (!moved.Labels.ContainsKey(label))
                    {
                        return CommandErrors.NotFound("Label", label);
                    }

                    moved = moved with { Labels = moved.Labels.Update(label, l => l with { Position = l.Position + Delta }) };
                    break;
                case EntityKind.Text:
                    var text = new TextNoteId(item.Id);
                    if (!moved.Texts.ContainsKey(text))
                    {
                        return CommandErrors.NotFound("Text", text);
                    }

                    moved = moved with { Texts = moved.Texts.Update(text, t => t with { Position = t.Position + Delta }) };
                    break;
                case EntityKind.WireGraphic:
                    var graphic = new WireGraphicId(item.Id);
                    if (!moved.WireGraphics.ContainsKey(graphic))
                    {
                        return CommandErrors.NotFound("WireGraphic", graphic);
                    }

                    moved = moved with { WireGraphics = moved.WireGraphics.Update(graphic, Moved) };
                    break;
                case EntityKind.SheetGraphic:
                    var sheetGraphic = new SheetGraphicId(item.Id);
                    if (!moved.Graphics.ContainsKey(sheetGraphic))
                    {
                        return CommandErrors.NotFound("SheetGraphic", sheetGraphic);
                    }

                    moved = moved with { Graphics = moved.Graphics.Update(sheetGraphic, g => g with { Primitive = Moved(g.Primitive) }) };
                    break;
                default:
                    return CommandResult.Failure("MOVE_ITEM_UNSUPPORTED", $"A {item.Kind} cannot be moved on a sheet.", item.ToString());
            }
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, moved) });
    }

    private WireGraphic Moved(WireGraphic graphic) => graphic with
    {
        Start = Moved(graphic.Start),
        End = Moved(graphic.End),
        Vertices = ValueList.From(graphic.Vertices.Select(v => v + Delta)),
    };

    private GraphicAnchor Moved(GraphicAnchor anchor) =>
        anchor is OffSheetAnchor offSheet ? offSheet with { Position = offSheet.Position + Delta } : anchor;

    private Primitive Moved(Primitive primitive)
    {
        var moved = primitive switch
        {
            LinePrimitive l => (Primitive)new LinePrimitive(l.From + Delta, l.To + Delta),
            PolylinePrimitive pl => new PolylinePrimitive(ValueList.From(pl.Points.Select(p => p + Delta)), pl.Closed),
            ArcPrimitive a => new ArcPrimitive(a.Center + Delta, a.Radius, a.StartAngleDeg, a.SweepAngleDeg),
            CirclePrimitive c => new CirclePrimitive(c.Center + Delta, c.Radius),
            RectanglePrimitive r => new RectanglePrimitive(r.Corner1 + Delta, r.Corner2 + Delta),
            EllipsePrimitive e => new EllipsePrimitive(e.Center + Delta, e.RadiusX, e.RadiusY),
            TextPrimitive t => new TextPrimitive(t.Position + Delta, t.Text, t.HeightMm, t.HAlign, t.VAlign, t.Rotation),
            PathPrimitive p => p,
            _ => primitive,
        };

        return primitive.Style is not null ? moved with { Style = primitive.Style } : moved;
    }
}
