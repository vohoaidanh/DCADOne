// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>Replaces a device. Harness connectors follow part changes and default connector tags follow tag changes.</summary>
public sealed record UpdateDevice(Device Device) : DocumentCommand
{
    public override string Description => $"Edit device {Device.Tag}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Device.Tag}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        if (!document.Devices.TryGetValue(Device.Id, out var old))
        {
            return CommandErrors.NotFound("Device", Device.Id);
        }

        var device = old.Tag == Device.Tag ? Device : DocumentEdits.RetagConnectors(Device, old.Tag);
        if (DeviceParts.TryMain(document, context.Parts, device, out var part))
        {
            if (device.HarnessConnectors.Values.FirstOrDefault(c => c.Ext.Count > 0 && part.FindPort(c.PortId) is null) is { } holdsData)
            {
                return CommandResult.Failure("CHANGE_PART_CONNECTOR_DATA_LOST", $"Connector '{holdsData.Tag}' holds plugin data; use Change part to keep it.", $"device:{device.Id}");
            }

            device = DocumentEdits.SyncHarnessConnectors(device, part);
            if (DeviceParts.MainId(old) != part.Id && device.Functions.Equals(old.Functions))
            {
                // ADR 0023 §3: a device given another part takes the part's functions; a symbol of a function the new part
                // lacks shows the generated box until it is drawn again (Change part maps them instead).
                device = device with { Functions = DeviceParts.FunctionsOf(document, context.Parts, part) };
                var kept = device.Functions;
                SymbolInstance Follow(SymbolInstance s) => s.DeviceId != device.Id ? s
                    : s.IsBox ? s with { Box = s.Box.RemoveAll(f => !kept.ContainsKey(f.Id)) } // CR-50: an empty one is the generated box
                    : s.Function is { } f && !kept.ContainsKey(f) ? s with { Function = null } : s;
                document = document with
                {
                    Sheets = document.Sheets.UpdateAll(sheet => sheet with
                    {
                        Symbols = sheet.Symbols.UpdateAll(Follow),
                    }),
                };
            }
        }

        return CommandResult.Success(document with { Devices = document.Devices.SetItem(device.Id, device) });
    }
}
