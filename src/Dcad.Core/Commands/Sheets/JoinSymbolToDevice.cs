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

        if (!DeviceParts.TryBody(document, context.Parts, target, out var targetPart))
        {
            return CommandErrors.NotFound("Part", DeviceParts.MainText(target));
        }

        SymbolInstance moved;
        if (symbol.IsBox && (Role is null || symbol.Only is null))
        {
            // CR-50: a box joins a device whose part has its channels, none of them drawn yet (two boxes of one controller).
            var placed = SymbolResolver.PlacedRoles(document, context.Parts, Target);
            if (symbol.Functions.FirstOrDefault(f => !target.Functions.ContainsKey(f) || placed.Contains(f)) is { } missing)
            {
                return CommandResult.Failure("JOIN_NO_FREE", $"{target.Tag} has no free '{missing}'.", subject);
            }

            moved = symbol with { DeviceId = Target };
        }
        else if (Role is { } role)
        {
            // Free = the target's part draws the role and no placed symbol draws it yet (the same "placed" as MD-01's pieces).
            if (SymbolResolver.Find(document, context.Parts, targetPart, role) is null
                || SymbolResolver.PlacedRoles(document, context.Parts, Target).Contains(role))
            {
                return CommandResult.Failure("JOIN_NO_FREE", $"{target.Tag} has no free '{role}'.", subject);
            }

            moved = (symbol with { DeviceId = Target }).WithOnly(role);
        }
        else
        {
            // MD-03: a generated symbol joins as the generated box of the target (ADR 0023: a drawing never makes a piece the
            // part lacks; a box of some pins is a box function of the part).
            moved = symbol with { DeviceId = Target, Function = null };
        }

        moved = SymbolResolver.KeepChoice(document, context.Parts, target, moved);
        return SymbolMove.Apply(document, context.Parts, SheetId, symbol, Target, PinMap, moved, "JOIN");
    }
}
