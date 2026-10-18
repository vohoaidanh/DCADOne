// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Adds the drawing of a wire on a sheet.</summary>
public sealed record AddWireGraphic(SheetId SheetId, WireGraphic Graphic) : DocumentCommand
{
    public override string Description => "Draw wire";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (document.Sheets.Values.Any(s => s.WireGraphics.ContainsKey(Graphic.Id)))
        {
            return CommandErrors.AlreadyExists("Graphic", Graphic.Id);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { WireGraphics = sheet.WireGraphics.Add(Graphic.Id, Graphic) }) });
    }
}
