// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// Sets which pins a symbol instance shows (<see cref="SymbolInstance.PinSubset"/>; empty = all pins of its
/// symbol), e.g. one pin per ground symbol instance (docs/04-domain-model.md section 8).
/// </summary>
public sealed record SetSymbolPins(SheetId SheetId, SymbolInstanceId SymbolId, ValueList<LocalPinRef> Pins) : DocumentCommand
{
    public override string Description => "Set symbol pins";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.TryGetValue(SymbolId, out var current))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        if (current.Kind == SymbolInstanceKind.Bound)
        {
            // ADR 0021 §7: a bound symbol shows the pins it is bound to; it changes by binding.
            return CommandResult.Failure("SYMBOL_PINS_BOUND", "A bound symbol shows the pins it is bound to; bind it again instead.", $"symbol:{SymbolId}");
        }

        ArgumentNullException.ThrowIfNull(Pins);
        var symbols = sheet.Symbols.Update(SymbolId, s => s with { PinSubset = Pins });
        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Symbols = symbols }) });
    }
}
