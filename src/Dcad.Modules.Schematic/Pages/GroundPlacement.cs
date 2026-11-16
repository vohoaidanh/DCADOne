// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// Multi-instance ground symbols (docs/07-ui-ux.md section 6, docs/04-domain-model.md section 8): placing a
/// ground-point device that already has a symbol adds a new dynamic pin and a symbol showing only that pin, so
/// each local ground symbol is a real wire end. Existing symbols that showed all pins are pinned to the pins
/// they showed, so the new pin appears on the new symbol only. All in one <see cref="Transaction"/>.
/// </summary>
public static class GroundPlacement
{
    /// <summary><paramref name="command"/> unchanged, unless it places another symbol of a ground point.</summary>
    public static IDocumentCommand Expand(ProjectDocument document, IPartCatalog catalog, IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        if (command is not PlaceSymbol place
            || !document.Devices.TryGetValue(place.Symbol.DeviceId, out var device)
            || !PartResolver.TryResolve(document, catalog, device.PartId, out var part)
            || part.Category != PartCategory.GroundPoint
            || place.Symbol.PinSubset.Count > 0)
        {
            return command;
        }

        var existing = document.Sheets.Values
            .SelectMany(s => s.Symbols.Values.Where(x => x.DeviceId == device.Id).Select(x => (Sheet: s.Id, Symbol: x)))
            .ToList();
        if (existing.Count == 0 && device.DynamicPinCount > 0)
        {
            return command; // the first symbol shows the pins the device was created with
        }

        var oldPins = ValueList.From(PartPins.Enumerate(part, device.DynamicPinCount));
        var newPin = PartPins.Enumerate(part, device.DynamicPinCount + 1).Except(oldPins).Single();
        var commands = new List<IDocumentCommand> { new UpdateDevice(device with { DynamicPinCount = device.DynamicPinCount + 1 }) };
        commands.AddRange(existing.Where(x => x.Symbol.PinSubset.Count == 0 && x.Symbol.Kind != SymbolInstanceKind.Bound).Select(x => new SetSymbolPins(x.Sheet, x.Symbol.Id, oldPins)));
        commands.Add(place with { Symbol = place.Symbol with { PinSubset = [newPin] } });
        return new Transaction(SchematicStrings.Format(SchematicStrings.UndoPlace, $"{device.Tag} ({newPin.Port}.{newPin.Pin})"), commands);
    }
}
