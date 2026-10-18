// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Rotates symbols around their own insertion point.</summary>
public sealed record RotateSymbols(SheetId SheetId, ValueList<SymbolInstanceId> Symbols, Rotation By) : DocumentCommand
{
    public override string Description => "Rotate symbols";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        ArgumentNullException.ThrowIfNull(Symbols);
        if (Symbols.Any(id => !sheet.Symbols.ContainsKey(id)))
        {
            return CommandErrors.NotFound("Symbol", Symbols.First(id => !sheet.Symbols.ContainsKey(id)));
        }

        var symbols = sheet.Symbols;
        foreach (var id in Symbols.Distinct())
        {
            symbols = symbols.Update(id, s => s with { Rotation = s.Rotation.Add(By) });
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Symbols = symbols }) });
    }
}
