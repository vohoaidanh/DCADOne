// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Adds a signal label.</summary>
public sealed record AddLabel(SheetId SheetId, SignalLabel Label) : DocumentCommand
{
    public override string Description => $"Add label {Label.SignalName}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Label.SignalName}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (sheet.Labels.ContainsKey(Label.Id))
        {
            return CommandErrors.AlreadyExists("Label", Label.Id);
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Labels = sheet.Labels.Add(Label.Id, Label) }) });
    }
}
