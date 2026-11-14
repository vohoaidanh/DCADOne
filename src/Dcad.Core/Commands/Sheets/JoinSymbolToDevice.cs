// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// MD-03, CORE-F8, D-50: moves a placed symbol to a free <see cref="Role"/> of the <see cref="Target"/> device. Every wire
/// end on a pin the symbol shows moves through <see cref="PinMap"/> (old device pin → target pin), with its drawings, pin
/// notes, I/O assignments, bus members and shields; a wired pin with no counterpart refuses the whole join. The old device
/// goes when nothing is left on it (a provisional device made by symbol-first placing). Harness data is never moved or
/// dropped silently: a moved pin assigned in a harness refuses the join.
/// </summary>
public sealed record JoinSymbolToDevice(
    SheetId SheetId,
    SymbolInstanceId SymbolId,
    DeviceId Target,
    string? Role,
    ValueDictionary<LocalPinRef, LocalPinRef> PinMap) : DocumentCommand
{
    public override string Description => "Join symbol to device";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(PinMap);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.TryGetValue(SymbolId, out var symbol))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        if (!document.Devices.TryGetValue(Target, out var target))
        {
            return CommandErrors.NotFound("Device", Target);
        }

        var subject = $"symbol:{SymbolId}";
        if (symbol.DeviceId == Target)
        {
            return CommandResult.Failure("JOIN_SAME_DEVICE", "The symbol already belongs to this device.", subject);
        }

        if (!PartResolver.TryResolve(document, context.Parts, target.PartId, out var targetPart))
        {
            return CommandErrors.NotFound("Part", target.PartId);
        }

        SymbolInstance moved;
        if (Role is { } role)
        {
            // Free = the target's part draws the role and no placed symbol draws it yet (the same "placed" as MD-01's pieces).
            if (SymbolResolver.Find(document, context.Parts, targetPart, role) is null
                || SymbolResolver.PlacedRoles(document, context.Parts, Target).Contains(role))
            {
                return CommandResult.Failure("JOIN_NO_FREE", $"{target.Tag} has no free '{role}'.", subject);
            }

            moved = symbol with { DeviceId = Target, SymbolId = role, PinSubset = [], Library = null, Binding = ValueDictionary<string, LocalPinRef>.Empty };
        }
        else
        {
            // MD-03: a generated symbol (a connector's or an ECU's pins) joins as the target's pins the map names.
            moved = symbol with { DeviceId = Target, SymbolId = null, PinSubset = ValueList.From(PinMap.Values.Distinct()), Library = null, Binding = ValueDictionary<string, LocalPinRef>.Empty };
        }

        return SymbolMove.Apply(document, context.Parts, SheetId, symbol, Target, PinMap, moved, "JOIN");
    }
}
