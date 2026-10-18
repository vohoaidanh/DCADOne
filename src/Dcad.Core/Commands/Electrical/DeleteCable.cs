// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Deletes a cable; its wires are kept as single wires.</summary>
public sealed record DeleteCable(CableId CableId) : DocumentCommand
{
    public override string Description => "Delete cable";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Cables.ContainsKey(CableId))
        {
            return CommandErrors.NotFound("Cable", CableId);
        }

        return CommandResult.Success(document with
        {
            Cables = document.Cables.Remove(CableId),
            Wires = document.Wires.UpdateAll(w => w.CableId == CableId ? w with { CableId = null, CoreId = null } : w),
        });
    }
}
