// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>CR-48: takes the newest revision back. The wire numbers it locked stay locked: which were locked before it is not known.</summary>
public sealed record TakeBackRevision(string Rev) : DocumentCommand
{
    public override string Description => $"Take back revision {Rev}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Rev}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Revisions.Count > 0 && string.Equals(document.Revisions[^1].Rev, Rev, StringComparison.Ordinal)
            ? CommandResult.Success(document with { Revisions = [.. document.Revisions.Take(document.Revisions.Count - 1)] })
            : CommandErrors.NotFound("Revision", Rev);
    }
}
