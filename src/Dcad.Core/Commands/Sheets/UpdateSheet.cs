// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Updates sheet metadata: title, number, template, title block and extension fields (CMD-UPDSHEET).</summary>
public sealed record UpdateSheet(Sheet Sheet) : DocumentCommand
{
    public override string Description => $"Update sheet {Sheet.Number}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Sheet.Number}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Sheet);
        if (!document.Sheets.ContainsKey(Sheet.Id))
        {
            return CommandErrors.NotFound("Sheet", Sheet.Id);
        }

        return CommandResult.Success(document with
        {
            Sheets = document.Sheets.SetItem(Sheet.Id, Sheet),
        });
    }
}

