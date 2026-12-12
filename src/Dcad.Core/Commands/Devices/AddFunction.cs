// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>
/// ADR 0023 §3: gives a device with no part one more function (a fuse, a channel) under <paramref name="Id"/>; its points
/// become the device's pins. A device with a part has its part's functions only.
/// </summary>
public sealed record AddFunction(DeviceId DeviceId, string Id, DeviceFunction Function) : DocumentCommand
{
    public override string Description => $"Add function {Id}";

    public override IReadOnlyList<string> DescriptionArguments => [Id];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Function);
        if (!document.Devices.TryGetValue(DeviceId, out var device))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        if (device.Parts.Count > 0)
        {
            return DeviceFunctionErrors.HasPart(device);
        }

        if (string.IsNullOrWhiteSpace(Id) || device.Functions.ContainsKey(Id))
        {
            return CommandResult.Failure("FUNCTION_EXISTS", $"Device '{device.Tag}' already has a function '{Id}', or the id is empty.", $"device:{DeviceId}:function:{Id}");
        }

        var added = device with { Functions = device.Functions.SetItem(Id, Function with { PartFunction = null }) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(DeviceId, DocumentEdits.SyncOwnConnectors(document, context.Parts, added)) });
    }
}
