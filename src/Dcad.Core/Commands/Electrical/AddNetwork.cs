// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Adds a CAN / LIN / Ethernet network.</summary>
public sealed record AddNetwork(BusNetwork Network) : DocumentCommand
{
    public override string Description => $"Add network {Network.Name}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Network.Name}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Networks.ContainsKey(Network.Id)
            ? CommandErrors.AlreadyExists("Network", Network.Id)
            : CommandResult.Success(document with { Networks = document.Networks.Add(Network.Id, Network) });
    }
}
