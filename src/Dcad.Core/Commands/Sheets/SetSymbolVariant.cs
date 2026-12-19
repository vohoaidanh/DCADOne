// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// Changes the role a placed symbol draws (SY-22; null = the generated symbol showing every pin). Its pin subset named
/// the old role's pins, so it is cleared. A wire drawn to a pin the new role lacks rejects the change through the validator.
/// </summary>
public sealed record SetSymbolVariant(SheetId SheetId, SymbolInstanceId SymbolId, string? Variant) : DocumentCommand
{
    public override string Description => "Change symbol variant";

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

        if (current.IsBox)
        {
            return CommandResult.Failure("SYMBOL_IS_BOX", "A box is changed by choosing its channels.", $"symbol:{SymbolId}");
        }

        var symbols = sheet.Symbols.Update(SymbolId, s => s.Function == Variant ? s : s with { Function = Variant });
        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Symbols = symbols }) });
    }
}
