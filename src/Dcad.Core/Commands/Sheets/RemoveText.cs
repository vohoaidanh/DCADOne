// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Removes a free text.</summary>
public sealed record RemoveText(SheetId SheetId, TextNoteId TextId) : DocumentCommand
{
    public override string Description => "Remove text";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Texts.ContainsKey(TextId))
        {
            return CommandErrors.NotFound("Text", TextId);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Texts = sheet.Texts.Remove(TextId) }) });
    }
}
