// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>CR-50: channel boxes on the page - placing one, changing its channels.</summary>
public sealed partial class SheetEditorViewModel
{
    /// <summary>How far from the box a channel taken out of it is drawn (its card stands between, CR-51), and how far apart two of one side
    /// are.</summary>
    private const double TakenOutBesideMm = 60;
    private const double TakenOutMm = 40;
    private const double TakenOutStepMm = 35;

    /// <summary>The one channel box selected alone; null otherwise.</summary>
    public SymbolInstance? SelectedBox =>
        Sheet is { } sheet && SelectedSymbols is [var only] && sheet.Symbols.TryGetValue(only, out var symbol) && symbol.IsBox ? symbol : null;

    /// <summary>The next click places a box of <paramref name="functions"/> of <paramref name="deviceId"/>, or (null) of a new device of
    /// <paramref name="partId"/>; the channels this page draws alone move into it.</summary>
    public bool UsePlaceBox(DeviceId? deviceId, PartId partId, ValueList<BoxFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var catalog = _store.Context.Parts;
        Part? part;
        if (deviceId is { } known)
        {
            part = _store.Current.Devices.TryGetValue(known, out var device) && DeviceParts.TryBody(_store.Current, catalog, device, out var body) ? body : null;
        }
        else
        {
            part = PartResolver.TryResolve(_store.Current, catalog, partId, out var found) ? found : null;
        }

        if (part is null || functions.Count == 0)
        {
            return false;
        }

        var id = deviceId ?? DeviceId.New();
        string Tag() => _store.Current.Devices.TryGetValue(id, out var shown) ? shown.Tag
            : DeviceTagSuggester.Suggest(catalog, part, _store.Current.Devices.Values.Select(d => d.Tag));
        var look = SymbolResolver.ForInstance(_store.Current, catalog, part, new SymbolInstance { Id = default, DeviceId = id, Box = functions });
        var tool = new PlaceSymbolTool(id, SymbolInstanceId.New)
        {
            CanTurn = false, // its channels change sides instead
            Drawing = _ => look,
            Placing = (sheet, symbol) =>
            {
                _deviceFromPart = id;
                var place = new PlaceBox(sheet, symbol with { Function = null, Box = functions });
                var tag = Tag();
                return deviceId is not null ? place
                    : new Transaction(SchematicStrings.Format(SchematicStrings.UndoPlace, tag), [new AddDevice(new Device { Id = id, Tag = tag, Parts = DeviceParts.Only(part.Id) }), place]);
            },
        };
        UseTool(tool, "PLACEDEVICE", singleShot: true, "PLACEPART"); // a channel is drawn once: one box per choice
        PlacementOptions = new PlaceToolOptionsViewModel(this, tool, Tag, repeats: false);
        ClaimPlacementKeys();
        if (deviceId is null)
        {
            TakenInHand(Dcad.Sdk.Library.CatalogItemKey.Of(part.Id));
        }

        return true;
    }

    /// <summary>The box <paramref name="boxId"/> draws <paramref name="functions"/> from now on. A channel it no longer draws goes with its
    /// wires, or (<paramref name="takenOutAlone"/>) those with a wire are drawn alone beside the box.</summary>
    public bool SetBoxFunctions(SymbolInstanceId boxId, ValueList<BoxFunction> functions, bool takenOutAlone)
    {
        ArgumentNullException.ThrowIfNull(functions);
        return Sheet is { } sheet && sheet.Symbols.TryGetValue(boxId, out var box) && box.IsBox
            && Execute(new SetBox(SheetId, boxId, functions)
            {
                RemoveWires = !takenOutAlone,
                TakenOut = takenOutAlone ? TakenOut(sheet, box, functions) : [],
            });
    }

    /// <summary>The channels with a wire that leave the box, each drawn alone out from where its pin was.</summary>
    private ValueList<SymbolInstance> TakenOut(Sheet sheet, SymbolInstance box, ValueList<BoxFunction> functions)
    {
        var (document, catalog) = (_store.Current, _store.Context.Parts);
        if (!document.Devices.TryGetValue(box.DeviceId, out var device) || !DeviceParts.TryBody(document, catalog, device, out var part)
            || SymbolResolver.ForInstance(document, catalog, part, box) is not { } drawing)
        {
            return [];
        }

        var wired = sheet.WireGraphics.Values.SelectMany(g => new[] { g.Start, g.End }).OfType<PinGraphicAnchor>().Where(a => a.Symbol == box.Id).Select(a => a.Pin).ToHashSet();
        var alone = new List<SymbolInstance>();
        var onSide = new Dictionary<Direction, (Point2 First, int Count)>();
        foreach (var id in box.Functions.Where(f => !functions.Any(k => k.Id == f)))
        {
            if (PartFunctions.Find(document, catalog, part, id) is not { } function
                || !function.Points.Values.Any(wired.Contains)
                || drawing.PinAnchors.FirstOrDefault(a => function.Points.Values.Contains(a.Pin)) is not { } was
                || Alone(id, was.Outward) is not { } single
                || SymbolResolver.ForInstance(document, catalog, part, single)?.PinAnchors.FirstOrDefault(a => a.Pin == was.Pin) is not { } pin)
            {
                continue;
            }

            var (first, count) = onSide.TryGetValue(was.Outward, out var before) ? before : (box.ToPage(was.Position), 0);
            onSide[was.Outward] = (first, count + 1);
            var (away, next) = was.Outward switch
            {
                Direction.Left => (new Point2(-TakenOutBesideMm, 0), new Point2(0, -TakenOutStepMm)),
                Direction.Right => (new Point2(TakenOutBesideMm, 0), new Point2(0, -TakenOutStepMm)),
                Direction.Up => (new Point2(0, TakenOutMm), new Point2(TakenOutStepMm + 5, 0)),
                _ => (new Point2(0, -TakenOutMm), new Point2(TakenOutStepMm + 5, 0)),
            };
            var at = first + away + new Point2(next.X * count, next.Y * count);
            alone.Add(single with { Position = at - pin.Position });
        }

        return ValueList.From(alone);

        // CR-51: an I/O channel on its card, the pin the way it was.
        SymbolInstance? Alone(string id, Direction outward)
        {
            var single = new SymbolInstance
            {
                Id = SymbolInstanceId.New(),
                DeviceId = box.DeviceId,
                Function = id,
                Rotation = outward switch { Direction.Right => Rotation.R90, Direction.Up => Rotation.R180, Direction.Left => Rotation.R270, _ => Rotation.R0 },
            };
            return ChannelBox.IsCardOf(document, catalog, part, id) ? ChannelBox.Card(single) : single with { Rotation = Rotation.R0 };
        }
    }
}
