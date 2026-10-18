// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Assigns a harness-side connector to a harness (or clears it). Changing harness clears its topology node.</summary>
public sealed record AssignConnectorToHarness(DevicePortRef Connector, HarnessId? HarnessId) : DocumentCommand
{
    public override string Description => "Assign connector to harness";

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

        var updated = connector.HarnessId == HarnessId ? connector : connector with { HarnessId = HarnessId, NodeId = null };
        var newDevice = device with { HarnessConnectors = device.HarnessConnectors.SetItem(Connector.Port, updated) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(device.Id, newDevice) });
    }
}
