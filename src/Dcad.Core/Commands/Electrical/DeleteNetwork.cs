// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Deletes a network definition (wires are kept).</summary>
public sealed record DeleteNetwork(NetworkId NetworkId) : DocumentCommand
{
    public override string Description => "Delete network";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Networks.ContainsKey(NetworkId)
            ? CommandResult.Success(document with { Networks = document.Networks.Remove(NetworkId) })
            : CommandErrors.NotFound("Network", NetworkId);
    }
}
