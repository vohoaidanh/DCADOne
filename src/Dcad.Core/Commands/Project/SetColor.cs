// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Adds or replaces a color code.</summary>
public sealed record SetColor(ColorDefinition Color) : DocumentCommand
{
    public override string Description => $"Set color {Color.Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Color.Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return CommandResult.Success(document with { ColorTable = document.ColorTable.SetItem(Color.Code, Color) });
    }
}
