// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Replaces a network (members, terminations...).</summary>
public sealed record UpdateNetwork(BusNetwork Network) : DocumentCommand
{
    public override string Description => $"Edit network {Network.Name}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Network.Name}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Networks.ContainsKey(Network.Id)
            ? CommandResult.Success(document with { Networks = document.Networks.SetItem(Network.Id, Network) })
            : CommandErrors.NotFound("Network", Network.Id);
    }
}
