// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>A pure function from one document snapshot to the next (ADR 0005).</summary>
public interface IDocumentCommand
{
    string Description { get; }

    /// <summary>DP-G4: the key the shell looks up for the undo step's words in the user's language (its English is
    /// <see cref="Description"/>); by default the command's type name.</summary>
    string DescriptionKey => GetType().Name;

    /// <summary>DP-G4: what fills <c>{0}</c>, <c>{1}</c>... of the translated words (a tag, a number); none by default.</summary>
    IReadOnlyList<string> DescriptionArguments => [];

    CommandResult Apply(ProjectDocument document, CommandContext context);
}
