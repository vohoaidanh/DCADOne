// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>Deletes a device with its wires, symbols and drawings; child devices are kept without parent.</summary>
public sealed record DeleteDevice(DeviceId DeviceId) : DocumentCommand
{
    public override string Description => "Delete device";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.ContainsKey(DeviceId))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        var wires = document.Wires.Values.Where(w => w.Touches(DeviceId)).Select(w => w.Id).ToHashSet();
        var result = DocumentEdits.RemoveWires(document, wires);
        result = result with
        {
            Sheets = result.Sheets.UpdateAll(sheet => DocumentEdits.RemoveSymbols(
                sheet,
                sheet.Symbols.Values.Where(s => s.DeviceId == DeviceId).Select(s => s.Id).ToHashSet())),
            Devices = result.Devices.Remove(DeviceId).UpdateAll(d => d with
            {
                ParentId = d.ParentId == DeviceId ? null : d.ParentId,
                IoAssignments = d.IoAssignments.UpdateAll(a => a.LoadDeviceId == DeviceId ? a with { LoadDeviceId = null } : a),
            }),
            Networks = result.Networks.UpdateAll(n => n with
            {
                Members = n.Members.RemoveAll(m => m.Device == DeviceId),
                Terminations = n.Terminations.RemoveAll(t => t.Device == DeviceId),
            }),
            Cables = result.Cables.UpdateAll(c => c with
            {
                ShieldA = c.ShieldA?.Device == DeviceId ? null : c.ShieldA,
                ShieldB = c.ShieldB?.Device == DeviceId ? null : c.ShieldB,
            }),
        };
        return CommandResult.Success(result);
    }
}
