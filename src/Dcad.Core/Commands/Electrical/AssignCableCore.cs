// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Puts a wire on a cable core (moving it from any other core) or frees the core.</summary>
public sealed record AssignCableCore(CableId CableId, string CoreId, WireId? WireId) : DocumentCommand
{
    public override string Description => $"Assign cable core {CoreId}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{CoreId}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Cables.TryGetValue(CableId, out var cable))
        {
            return CommandErrors.NotFound("Cable", CableId);
        }

        var result = document;
        if (cable.Cores.TryGetValue(CoreId, out var previous))
        {
            result = CableCores.Unlink(result, previous);
        }

        if (WireId is { } wire)
        {
            if (!result.Wires.ContainsKey(wire))
            {
                return CommandErrors.NotFound("Wire", wire);
            }

            result = CableCores.Link(result, CableId, CoreId, wire);
        }

        return CommandResult.Success(result);
    }
}
