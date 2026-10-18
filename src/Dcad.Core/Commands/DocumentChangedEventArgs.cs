// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands;

public sealed class DocumentChangedEventArgs(ProjectDocument before, ProjectDocument after, ChangeSet changes, DocumentChangeKind kind, string description)
    : EventArgs
{
    public ProjectDocument Before { get; } = before;

    public ProjectDocument After { get; } = after;

    public ChangeSet Changes { get; } = changes;

    public DocumentChangeKind Kind { get; } = kind;

    public string Description { get; } = description;
}
