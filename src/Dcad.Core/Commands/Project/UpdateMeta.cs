// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Replaces the project name, description and author.</summary>
public sealed record UpdateMeta(ProjectMeta Meta) : DocumentCommand
{
    public override string Description => "Edit project properties";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Meta);
        return CommandResult.Success(document with { Meta = Meta with { FormatVersion = document.Meta.FormatVersion } });
    }
}
