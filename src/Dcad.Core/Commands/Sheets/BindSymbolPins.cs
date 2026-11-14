// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// ADR 0021 §7, MD-14: makes a placed symbol a bound instance - <see cref="Library"/> drawn with <see cref="Binding"/>
/// (symbol pin → pin of <see cref="Device"/>). Wire ends on the pins it showed move by symbol pin (symbol pin Q0 was on
/// X1:12, now X1:20: the wire end moves to X1:20). Another device is a join: the old device goes when nothing is left
/// on it. One step.
/// </summary>
public sealed record BindSymbolPins(
    SheetId SheetId,
    SymbolInstanceId SymbolId,
    DeviceId Device,
    SymbolRef Library,
    ValueDictionary<string, LocalPinRef> Binding) : DocumentCommand
{
    public override string Description => "Bind symbol pins";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(Binding);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.TryGetValue(SymbolId, out var symbol))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        if (!document.Devices.TryGetValue(symbol.DeviceId, out var old) || !PartResolver.TryResolve(document, context.Parts, old.PartId, out var oldPart))
        {
            return CommandErrors.NotFound("Device", symbol.DeviceId);
        }

        // Where each symbol pin is now: its binding, or its role's map.
        var now = symbol.Kind == SymbolInstanceKind.Bound
            ? symbol.Binding
            : symbol.Role is { } role && oldPart.SymbolMaps.FirstOrDefault(m => m.Role == role) is { } map ? map.PinMap : ValueDictionary<string, LocalPinRef>.Empty;
        var pinMap = ValueDictionary.Create(now.Where(e => Binding.ContainsKey(e.Key)).Select(e => new KeyValuePair<LocalPinRef, LocalPinRef>(e.Value, Binding[e.Key])));
        var moved = symbol with { DeviceId = Device, SymbolId = null, PinSubset = [], Library = Library, Binding = Binding };
        return SymbolMove.Apply(document, context.Parts, SheetId, symbol, Device, pinMap, moved, "BIND");
    }
}
