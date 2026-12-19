// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// CR-50: places a channel box (<see cref="SymbolInstance.Box"/>). A channel the page draws already, alone or in another box, moves into
/// this one with the wires drawn to it; one drawn on another page refuses the box.
/// </summary>
public sealed record PlaceBox(SheetId SheetId, SymbolInstance Symbol) : DocumentCommand
{
    public override string Description => "Place box";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(Symbol);
        if (Symbol.Box.Count == 0)
        {
            return BoxEdits.Empty(Symbol.Id);
        }

        var placed = new PlaceSymbol(SheetId, Symbol).Execute(document, context);
        return placed.Succeeded ? BoxEdits.Gather(placed.Document, context.Parts, SheetId, Symbol) : placed;
    }
}

/// <summary>
/// CR-50: changes which functions a channel box draws, their order and sides. A function given to it moves in as by <see cref="PlaceBox"/>.
/// One taken away is drawn alone by its symbol in <see cref="TakenOut"/>, with its wires; with no symbol given its wires are removed when
/// <see cref="RemoveWires"/> says so, else the change is refused. A wire shaped by hand is routed again only when its pin moved.
/// </summary>
public sealed record SetBox(SheetId SheetId, SymbolInstanceId SymbolId, ValueList<BoxFunction> Functions) : DocumentCommand
{
    public override string Description => "Change box";

    /// <summary>The new symbols that draw functions the box no longer does.</summary>
    public ValueList<SymbolInstance> TakenOut { get; init; } = [];

    public bool RemoveWires { get; init; }

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(Functions);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.TryGetValue(SymbolId, out var box) || !document.Devices.TryGetValue(box.DeviceId, out var device)
            || !DeviceParts.TryBody(document, context.Parts, device, out var part))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        if (!box.IsBox)
        {
            return CommandResult.Failure("SYMBOL_NOT_BOX", "The symbol is not a box.", $"symbol:{SymbolId}");
        }

        if (Functions.Count == 0)
        {
            return BoxEdits.Empty(SymbolId);
        }

        if (SymbolLock.IsLocked(box))
        {
            return BoxEdits.Locked(box);
        }

        var before = BoxEdits.PinsOnPage(document, context.Parts, part, box);
        var wanted = Functions.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var gone = box.Functions.Where(f => !wanted.Contains(f)).ToList();
        foreach (var function in gone)
        {
            var pins = BoxEdits.PinsOf(document, context.Parts, part, function);
            if (TakenOut.FirstOrDefault(t => t.Function == function) is { } alone)
            {
                var placed = new PlaceSymbol(SheetId, alone).Execute(document, context);
                if (!placed.Succeeded)
                {
                    return placed;
                }

                document = placed.Document;
                document = document with { Sheets = document.Sheets.SetItem(SheetId, BoxEdits.Rehang(document.Sheets[SheetId], SymbolId, alone.Id, pins)) };
                continue;
            }

            var wires = document.Sheets[SheetId].WireGraphics.Values
                .Where(g => DocumentEdits.Anchors(g).Any(a => a.Symbol == SymbolId && pins.Contains(a.Pin))).Select(g => g.WireId).ToHashSet();
            if (wires.Count > 0 && !RemoveWires)
            {
                return CommandResult.Failure("BOX_WIRED", $"Channel '{function}' of {device.Tag} has a wire drawn to it.", $"symbol:{SymbolId}");
            }

            document = DocumentEdits.RemoveWires(document, wires);
        }

        box = box with { Box = Functions };
        document = document with { Sheets = document.Sheets.Update(SheetId, s => s with { Symbols = s.Symbols.SetItem(SymbolId, box) }) };
        var gathered = BoxEdits.Gather(document, context.Parts, SheetId, box);
        if (!gathered.Succeeded)
        {
            return gathered;
        }

        var after = BoxEdits.PinsOnPage(document, context.Parts, part, box);
        bool Moved(GraphicAnchor anchor) => anchor is PinGraphicAnchor pin && pin.Symbol == SymbolId
            && before.TryGetValue(pin.Pin, out var was) && after.TryGetValue(pin.Pin, out var now) && was != now;
        document = gathered.Document;
        return CommandResult.Success(document with
        {
            Sheets = document.Sheets.Update(SheetId, s => s with
            {
                WireGraphics = s.WireGraphics.UpdateAll(g => Moved(g.Start) || Moved(g.End) ? BoxEdits.Auto(g) : g),
            }),
        });
    }
}

/// <summary>What placing and changing a channel box share.</summary>
internal static class BoxEdits
{
    public static CommandResult Empty(SymbolInstanceId symbol) =>
        CommandResult.Failure("BOX_EMPTY", "A box draws at least one channel.", $"symbol:{symbol}");

    public static CommandResult Locked(SymbolInstance symbol) =>
        CommandResult.Failure("BOX_LOCKED", "The symbol is locked.", $"symbol:{symbol.Id}");

    public static HashSet<LocalPinRef> PinsOf(ProjectDocument document, IPartCatalog catalog, Part part, string function) =>
        PartFunctions.Find(document, catalog, part, function)?.Points.Values.ToHashSet() ?? [];

    public static Dictionary<LocalPinRef, Point2> PinsOnPage(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance box) =>
        SymbolResolver.ForInstance(document, catalog, part, box)?.PinAnchors.ToDictionary(a => a.Pin, a => box.ToPage(a.Position)) ?? [];

    public static WireGraphic Auto(WireGraphic graphic) => graphic with { Routing = WireRouting.Auto, Vertices = [] };

    /// <summary>The wires drawn to <paramref name="pins"/> of one symbol, drawn to another instead, routed anew.</summary>
    public static Sheet Rehang(Sheet sheet, SymbolInstanceId from, SymbolInstanceId to, HashSet<LocalPinRef> pins)
    {
        bool On(GraphicAnchor anchor) => anchor is PinGraphicAnchor pin && pin.Symbol == from && pins.Contains(pin.Pin);
        GraphicAnchor Follow(GraphicAnchor anchor) => On(anchor) ? (PinGraphicAnchor)anchor with { Symbol = to } : anchor;
        return sheet with
        {
            WireGraphics = sheet.WireGraphics.UpdateAll(g => On(g.Start) || On(g.End) ? Auto(g) with { Start = Follow(g.Start), End = Follow(g.End) } : g),
        };
    }

    /// <summary>The channels of <paramref name="box"/> other symbols of the page draw leave them for the box, with their wires.</summary>
    public static CommandResult Gather(ProjectDocument document, IPartCatalog catalog, SheetId sheetId, SymbolInstance box)
    {
        if (!document.Devices.TryGetValue(box.DeviceId, out var device) || !DeviceParts.TryBody(document, catalog, device, out var part))
        {
            return CommandErrors.NotFound("Device", box.DeviceId);
        }

        foreach (var function in box.Functions)
        {
            foreach (var (page, other) in document.Sheets.Values.SelectMany(s => s.Symbols.Values.Select(y => (s.Id, y)))
                .Where(x => x.y.Id != box.Id && x.y.DeviceId == box.DeviceId && x.y.Draws(function)).ToList())
            {
                if (page != sheetId)
                {
                    return CommandResult.Failure("BOX_DRAWN_ELSEWHERE", $"Channel '{function}' of {device.Tag} is drawn on another page.", $"symbol:{other.Id}");
                }

                if (SymbolLock.IsLocked(other))
                {
                    return Locked(other);
                }

                var sheet = Rehang(document.Sheets[sheetId], other.Id, box.Id, PinsOf(document, catalog, part, function));
                document = document with { Sheets = document.Sheets.SetItem(sheetId, DocumentEdits.RemoveFunctions(sheet, other.Id, [function])) };
            }
        }

        return CommandResult.Success(document);
    }
}
