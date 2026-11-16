// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Removes a color code. Wires still using it are reported by DRC (DATA003), not changed.</summary>
public sealed record RemoveColor(string Code) : DocumentCommand
{
    public override string Description => $"Remove color {Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.ColorTable.ContainsKey(Code)
            ? CommandResult.Success(document with { ColorTable = document.ColorTable.Remove(Code) })
            : CommandErrors.NotFound("Color", Code);
    }
}
