// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Appends a revision entry.</summary>
public sealed record AddRevision(Revision Revision) : DocumentCommand
{
    public override string Description => $"Add revision {Revision.Rev}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Revision.Rev}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return CommandResult.Success(document with { Revisions = document.Revisions.Add(Revision) });
    }
}
