// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>A pure function from one document snapshot to the next (ADR 0005).</summary>
public interface IDocumentCommand
{
    string Description { get; }

    CommandResult Apply(ProjectDocument document, CommandContext context);
}
