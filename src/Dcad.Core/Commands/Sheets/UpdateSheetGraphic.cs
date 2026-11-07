// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Updates a graphic or shape on a sheet (CMD-GRAPHIC).</summary>
public sealed record UpdateSheetGraphic(SheetId SheetId, SheetGraphic Graphic) : DocumentCommand
{
    public override string Description => "Update graphic";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Graphics.ContainsKey(Graphic.Id))
        {
            return CommandErrors.NotFound("SheetGraphic", Graphic.Id);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Graphics = sheet.Graphics.SetItem(Graphic.Id, Graphic) }) });
    }
}

