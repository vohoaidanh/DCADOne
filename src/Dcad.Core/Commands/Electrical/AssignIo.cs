// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Adds or replaces one I/O list row of an ECU / controller.</summary>
public sealed record AssignIo(DeviceId DeviceId, IoAssignment Assignment) : DocumentCommand
{
    public override string Description => $"Assign I/O {Assignment.Pin}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Assignment.Pin}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(DeviceId, out var device))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        var updated = device with { IoAssignments = device.IoAssignments.SetItem(Assignment.Pin, Assignment) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(DeviceId, updated) });
    }
}
