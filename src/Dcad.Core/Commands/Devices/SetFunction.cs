// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>
/// ADR 0023 §3, §8: changes a device function's type, values, signal, load or notes; its points stay (which pins it is). A
/// function of the device's part keeps its template and may take only the template's type or one of its alternatives.
/// </summary>
public sealed record SetFunction(DeviceId DeviceId, string Id, DeviceFunction Function) : DocumentCommand
{
    public override string Description => $"Change function {Id}";

    public override IReadOnlyList<string> DescriptionArguments => [Id];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Function);
        if (!document.Devices.TryGetValue(DeviceId, out var device))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        if (!device.Functions.TryGetValue(Id, out var old))
        {
            return CommandErrors.NotFound("Function", Id);
        }

        if (!old.Points.Equals(Function.Points))
        {
            return CommandResult.Failure("FUNCTION_POINTS_CHANGED", $"Function '{Id}' of '{device.Tag}' keeps its pins.", $"device:{DeviceId}:function:{Id}");
        }

        var changed = device with { Functions = device.Functions.SetItem(Id, Function with { PartFunction = old.PartFunction }) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(DeviceId, DocumentEdits.SyncOwnConnectors(document, context.Parts, changed)) });
    }
}
