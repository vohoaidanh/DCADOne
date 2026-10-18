// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Replaces the project settings.</summary>
public sealed record UpdateSettings(ProjectSettings Settings) : DocumentCommand
{
    public override string Description => "Edit project settings";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return CommandResult.Success(document with { Settings = Settings });
    }
}
