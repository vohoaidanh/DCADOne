// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Changes a sheet title.</summary>
public sealed record RenameSheet(SheetId SheetId, string Title) : DocumentCommand
{
    public override string Description => "Rename sheet";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Title = Title }) });
    }
}
