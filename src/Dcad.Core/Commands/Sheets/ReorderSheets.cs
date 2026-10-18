// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Renumbers all sheets 1..n in the given order (must list every sheet exactly once).</summary>
public sealed record ReorderSheets(ValueList<SheetId> Order) : DocumentCommand
{
    public override string Description => "Reorder sheets";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Order);
        if (Order.Count != document.Sheets.Count || Order.Distinct().Count() != Order.Count || Order.Any(id => !document.Sheets.ContainsKey(id)))
        {
            return CommandResult.Failure("SHEET_ORDER_INVALID", "The order must list every sheet exactly once.", "project");
        }

        var sheets = document.Sheets;
        for (var i = 0; i < Order.Count; i++)
        {
            sheets = sheets.Update(Order[i], s => s with { Number = i + 1 });
        }

        return CommandResult.Success(document with { Sheets = sheets });
    }
}
