// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Wires;

/// <summary>Moves one end of a wire to another pin; drawings anchored to the old pin are removed.</summary>
public sealed record ReconnectWireEnd(WireId WireId, WireEnd End, PinRef Pin) : DocumentCommand
{
    public override string Description => "Reconnect wire";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Wires.TryGetValue(WireId, out var wire))
        {
            return CommandErrors.NotFound("Wire", WireId);
        }

        var old = wire.End(End);
        var updated = End == WireEnd.A ? wire with { A = Pin } : wire with { B = Pin };
        var result = document with { Wires = document.Wires.SetItem(WireId, updated) };
        return CommandResult.Success(old == Pin ? result : DocumentEdits.RemoveGraphicsAtPin(result, WireId, old));
    }
}
