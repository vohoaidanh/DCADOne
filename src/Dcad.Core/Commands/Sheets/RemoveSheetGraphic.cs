// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Removes a graphic or shape from a sheet (CMD-GRAPHIC).</summary>
public sealed record RemoveSheetGraphic(SheetId SheetId, SheetGraphicId GraphicId) : DocumentCommand
{
    public override string Description => "Remove graphic";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Graphics.ContainsKey(GraphicId))
        {
            return CommandErrors.NotFound("SheetGraphic", GraphicId);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Graphics = sheet.Graphics.Remove(GraphicId) }) });
    }
}

