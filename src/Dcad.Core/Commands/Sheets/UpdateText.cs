// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Updates a free text note on a sheet (CMD-UPDTEXT).</summary>
public sealed record UpdateText(SheetId SheetId, TextNote Note) : DocumentCommand
{
    public override string Description => "Update text";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Texts.ContainsKey(Note.Id))
        {
            return CommandErrors.NotFound("Text", Note.Id);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Texts = sheet.Texts.SetItem(Note.Id, Note) }) });
    }
}

