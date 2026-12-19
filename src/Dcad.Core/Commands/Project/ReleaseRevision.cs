// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>CR-48: releases the project as <paramref name="Revision"/>: the revision is added and every wire number locked, so a
/// renumber never changes a number that has left the house.</summary>
public sealed record ReleaseRevision(Revision Revision) : DocumentCommand
{
    public override string Description => $"Release revision {Revision.Rev}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Revision.Rev}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (string.IsNullOrWhiteSpace(Revision.Rev))
        {
            return CommandResult.Failure("REVISION_INDEX_EMPTY", "A revision needs an index.", "revision:");
        }

        return CommandResult.Success(document with
        {
            Revisions = document.Revisions.Add(Revision),
            Wires = document.Wires.SetItems(document.Wires.Where(w => !w.Value.NumberLocked).Select(w => KeyValuePair.Create(w.Key, w.Value with { NumberLocked = true }))),
        });
    }
}
