// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Places a symbol of a device on a sheet.</summary>
public sealed record PlaceSymbol(SheetId SheetId, SymbolInstance Symbol) : DocumentCommand
{
    public override string Description => "Place symbol";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (document.Sheets.Values.Any(s => s.Symbols.ContainsKey(Symbol.Id)))
        {
            return CommandErrors.AlreadyExists("Symbol", Symbol.Id);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Symbols = sheet.Symbols.Add(Symbol.Id, Symbol) }) });
    }
}
