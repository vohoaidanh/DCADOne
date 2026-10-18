// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Wires;

/// <summary>Deletes a wire, its drawings and its cable core assignment; attached labels are detached.</summary>
public sealed record DeleteWire(WireId WireId) : DocumentCommand
{
    public override string Description => "Delete wire";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Wires.ContainsKey(WireId)
            ? CommandResult.Success(DocumentEdits.RemoveWires(document, new HashSet<WireId> { WireId }))
            : CommandErrors.NotFound("Wire", WireId);
    }
}
