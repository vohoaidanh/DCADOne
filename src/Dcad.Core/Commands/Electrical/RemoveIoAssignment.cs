// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Removes one I/O list row.</summary>
public sealed record RemoveIoAssignment(DeviceId DeviceId, LocalPinRef Pin) : DocumentCommand
{
    public override string Description => $"Remove I/O {Pin}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Pin}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(DeviceId, out var device))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        if (!device.IoAssignments.ContainsKey(Pin))
        {
            return CommandErrors.NotFound("Io", Pin);
        }

        var updated = device with { IoAssignments = device.IoAssignments.Remove(Pin) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(DeviceId, updated) });
    }
}
