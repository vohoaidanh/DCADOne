// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Places a connector on a node of its harness topology (or removes it from the topology).</summary>
public sealed record PlaceConnectorOnNode(DevicePortRef Connector, NodeId? NodeId) : DocumentCommand
{
    public override string Description => "Place connector on node";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(Connector.Device, out var device))
        {
            return CommandErrors.NotFound("Device", Connector.Device);
        }

        if (!device.HarnessConnectors.TryGetValue(Connector.Port, out var connector))
        {
            return CommandErrors.NotFound("Connector", Connector);
        }

        if (NodeId is not null && connector.HarnessId is null)
        {
            return CommandResult.Failure("CONNECTOR_NOT_IN_HARNESS", "Assign the connector to a harness first.", $"connector:{Connector}");
        }

        var newDevice = device with { HarnessConnectors = device.HarnessConnectors.SetItem(Connector.Port, connector with { NodeId = NodeId }) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(device.Id, newDevice) });
    }
}
