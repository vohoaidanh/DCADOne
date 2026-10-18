// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Removes a symbol and the wire drawings anchored to it. The device and its wires are kept.</summary>
public sealed record RemoveSymbol(SheetId SheetId, SymbolInstanceId SymbolId) : DocumentCommand
{
    public override string Description => "Remove symbol";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.ContainsKey(SymbolId))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, DocumentEdits.RemoveSymbols(sheet, new HashSet<SymbolInstanceId> { SymbolId })) });
    }
}
