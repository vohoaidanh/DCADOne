// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Removes a signal label.</summary>
public sealed record RemoveLabel(SheetId SheetId, SignalLabelId LabelId) : DocumentCommand
{
    public override string Description => "Remove label";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Labels.ContainsKey(LabelId))
        {
            return CommandErrors.NotFound("Label", LabelId);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Labels = sheet.Labels.Remove(LabelId) }) });
    }
}
