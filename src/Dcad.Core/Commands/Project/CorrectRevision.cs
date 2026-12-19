// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>CR-48: corrects what the newest revision says. What was released stays: its harnesses and its fingerprint. An older
/// revision cannot be changed.</summary>
public sealed record CorrectRevision(string Rev, DateTimeOffset Date, string Author, string Text) : DocumentCommand
{
    public override string Description => $"Correct revision {Rev}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Rev}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Revisions.Count == 0)
        {
            return CommandErrors.NotFound("Revision", Rev);
        }

        if (string.IsNullOrWhiteSpace(Rev))
        {
            return CommandResult.Failure("REVISION_INDEX_EMPTY", "A revision needs an index.", "revision:");
        }

        var newest = document.Revisions[^1] with { Rev = Rev, Date = Date, Author = Author, Description = Text };
        return CommandResult.Success(document with { Revisions = [.. document.Revisions.Take(document.Revisions.Count - 1), newest] });
    }
}
