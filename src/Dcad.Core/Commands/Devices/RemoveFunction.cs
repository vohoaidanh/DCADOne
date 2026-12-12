// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>
/// ADR 0023 §3: takes a function, and with it its pins, from a device with no part - unless a symbol draws it or a wire
/// lands on one of its pins.
/// </summary>
public sealed record RemoveFunction(DeviceId DeviceId, string Id) : DocumentCommand
{
    public override string Description => $"Remove function {Id}";

    public override IReadOnlyList<string> DescriptionArguments => [Id];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(DeviceId, out var device))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        if (!device.Functions.TryGetValue(Id, out var function))
        {
            return CommandErrors.NotFound("Function", Id);
        }

        if (device.Parts.Count > 0)
        {
            return DeviceFunctionErrors.HasPart(device);
        }

        var pins = function.Points.Values.Select(p => new PinRef(DeviceId, p)).ToHashSet();
        var drawn = document.Sheets.Values.Any(s => s.Symbols.Values.Any(y => y.DeviceId == DeviceId && y.Function == Id));
        if (drawn || document.Wires.Values.Any(w => pins.Contains(w.A) || pins.Contains(w.B)))
        {
            return CommandResult.Failure("FUNCTION_IN_USE", $"Function '{Id}' of '{device.Tag}' is drawn or wired.", $"device:{DeviceId}:function:{Id}");
        }

        var removed = device with { Functions = device.Functions.Remove(Id) };
        return CommandResult.Success(document with { Devices = document.Devices.SetItem(DeviceId, DocumentEdits.SyncOwnConnectors(document, context.Parts, removed)) });
    }
}
