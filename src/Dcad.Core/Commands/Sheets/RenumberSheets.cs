// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Renumbers sheets with explicit new numbers (PG-09, CMD-RENUMBER).</summary>
public sealed record RenumberSheets(ValueDictionary<SheetId, int> Renumbering) : DocumentCommand
{
    public override string Description => "Renumber sheets";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Renumbering);

        if (Renumbering.Count == 0)
        {
            return CommandResult.Success(document);
        }

        foreach (var (sheetId, newNumber) in Renumbering)
        {
            if (!document.Sheets.ContainsKey(sheetId))
            {
                return CommandErrors.NotFound("Sheet", sheetId);
            }

            if (newNumber < 1)
            {
                return CommandResult.Failure("SHEET_NUMBER_INVALID", "Sheet numbers start at 1.", $"sheet:{sheetId}");
            }
        }

        var targetNumbers = new HashSet<int>();
        foreach (var sheet in document.Sheets.Values)
        {
            var num = Renumbering.TryGetValue(sheet.Id, out var newNum) ? newNum : sheet.Number;
            if (!targetNumbers.Add(num))
            {
                return CommandResult.Failure("SHEET_NUMBER_DUPLICATE", $"Duplicate sheet number {num}.", $"sheet:{sheet.Id}");
            }
        }

        var sheets = document.Sheets;
        foreach (var (sheetId, newNumber) in Renumbering)
        {
            sheets = sheets.Update(sheetId, s => s with { Number = newNumber });
        }

        return CommandResult.Success(document with { Sheets = sheets });
    }
}
