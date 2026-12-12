// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// A ground point drawn in several places (docs/07-ui-ux.md section 6, ADR 0023 §3 "làm giống Capital"): each symbol draws a
/// place of its own - a ground-point function with its own pin - so each local ground symbol is a real wire end, and every
/// place is one node. A place nothing draws yet is drawn first.
/// </summary>
public static class GroundPlacement
{
    /// <summary>
    /// A ground symbol placed for ground point <paramref name="symbol"/>'s device: a place of it (<see cref="Expand"/>), or,
    /// for a ground point the project does not have yet, the new ground point with its first place - one step.
    /// </summary>
    public static IDocumentCommand Placing(ProjectDocument document, SheetId sheet, SymbolInstance symbol, string tag)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(symbol);
        if (document.Devices.TryGetValue(symbol.DeviceId, out var device))
        {
            return Place(document, device, sheet, symbol);
        }

        var made = ConnectionDevices.New(symbol.DeviceId, tag, FunctionTypes.GroundPoint, 1);
        return new Transaction(
            SchematicStrings.Format(SchematicStrings.UndoPlace, tag),
            [new AddDevice(made), new PlaceSymbol(sheet, symbol with { Function = made.Functions.Keys.First() })]);
    }

    /// <summary><paramref name="command"/> unchanged, unless it places a symbol of a ground point that names no place of it.</summary>
    public static IDocumentCommand Expand(ProjectDocument document, IPartCatalog catalog, IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return command is PlaceSymbol { Symbol.Function: null } place
               && document.Devices.TryGetValue(place.Symbol.DeviceId, out var device)
               && ConnectionDevices.Is(device, FunctionTypes.GroundPoint)
            ? Place(document, device, place.SheetId, place.Symbol)
            : command;
    }

    private static IDocumentCommand Place(ProjectDocument document, Device device, SheetId sheet, SymbolInstance symbol)
    {
        var drawn = document.Sheets.Values.SelectMany(s => s.Symbols.Values).Where(s => s.DeviceId == device.Id).Select(s => s.Function).ToHashSet();
        if (device.Functions.Keys.FirstOrDefault(id => !drawn.Contains(id)) is { } free)
        {
            return new PlaceSymbol(sheet, symbol with { Function = free });
        }

        var id = ConnectionDevices.NextId(device);
        var place = ConnectionDevices.Place(device, FunctionTypes.GroundPoint, 1);
        var pin = place.Points.Values.Single();
        return new Transaction(
            SchematicStrings.Format(SchematicStrings.UndoPlace, $"{device.Tag} ({pin.Port}.{pin.Pin})"),
            [new PlaceFunction(sheet, symbol with { Function = id }, place)]);
    }
}
