// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Replaces a wire drawing.</summary>
public sealed record UpdateWireGraphic(SheetId SheetId, WireGraphic Graphic) : DocumentCommand
{
    public override string Description => "Edit wire drawing";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.WireGraphics.ContainsKey(Graphic.Id))
        {
            return CommandErrors.NotFound("Graphic", Graphic.Id);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { WireGraphics = sheet.WireGraphics.SetItem(Graphic.Id, Graphic) }) });
    }
}
