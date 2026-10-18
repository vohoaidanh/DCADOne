// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Deletes a sheet with its drawings. Devices and wires are kept.</summary>
public sealed record DeleteSheet(SheetId SheetId) : DocumentCommand
{
    public override string Description => "Delete sheet";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Sheets.ContainsKey(SheetId)
            ? CommandResult.Success(document with { Sheets = document.Sheets.Remove(SheetId) })
            : CommandErrors.NotFound("Sheet", SheetId);
    }
}
