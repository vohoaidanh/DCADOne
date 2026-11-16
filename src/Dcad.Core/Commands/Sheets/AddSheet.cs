// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Adds a sheet.</summary>
public sealed record AddSheet(Sheet Sheet) : DocumentCommand
{
    public override string Description => $"Add sheet {Sheet.Number}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Sheet.Number}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Sheets.ContainsKey(Sheet.Id)
            ? CommandErrors.AlreadyExists("Sheet", Sheet.Id)
            : CommandResult.Success(document with { Sheets = document.Sheets.Add(Sheet.Id, Sheet) });
    }
}
