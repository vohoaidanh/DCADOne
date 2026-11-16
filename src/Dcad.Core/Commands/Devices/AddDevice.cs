// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>Adds a device and creates a harness connector for every port of its part.</summary>
public sealed record AddDevice(Device Device) : DocumentCommand
{
    public override string Description => $"Add device {Device.Tag}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Device.Tag}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        if (document.Devices.ContainsKey(Device.Id))
        {
            return CommandErrors.AlreadyExists("Device", Device.Id);
        }

        var device = PartResolver.TryResolve(document, context.Parts, Device.PartId, out var part)
            ? DocumentEdits.SyncHarnessConnectors(Device, part)
            : Device;
        return CommandResult.Success(document with { Devices = document.Devices.Add(device.Id, device) });
    }
}
