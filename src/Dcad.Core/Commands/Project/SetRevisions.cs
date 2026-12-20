// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>CR-52: the revision history as the user wrote it, oldest first: rows added, changed and removed by hand. A row that was
/// released keeps what was released with it (its harnesses, its fingerprint); no wire number is locked or freed.</summary>
public sealed record SetRevisions(ValueList<Revision> Revisions) : DocumentCommand
{
    public override string Description => "Edit the revision history";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Revisions.Any(r => string.IsNullOrWhiteSpace(r.Rev))
            ? CommandResult.Failure("REVISION_INDEX_EMPTY", "A revision needs an index.", "revision:")
            : CommandResult.Success(document with { Revisions = Revisions });
    }
}
