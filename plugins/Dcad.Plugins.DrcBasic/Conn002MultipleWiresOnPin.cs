// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>CONN002 (Warning): more than one wire on a non-splice/non-ground pin (docs/06 section 8).</summary>
public sealed class Conn002MultipleWiresOnPin : IDrcRule
{
    public string Id => "CONN002";

    private static readonly PartId[] ExemptParts = [BuiltInParts.Splice, BuiltInParts.GroundPoint];

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        var countByPin = new Dictionary<PinRef, int>();
        foreach (var wire in doc.Wires.Values)
        {
            countByPin[wire.A] = countByPin.GetValueOrDefault(wire.A) + 1;
            countByPin[wire.B] = countByPin.GetValueOrDefault(wire.B) + 1;
        }

        foreach (var (pin, count) in countByPin)
        {
            if (count < 2 || !doc.Devices.TryGetValue(pin.Device, out var device) || DeviceParts.MainId(device) is { } partId && ExemptParts.Contains(partId))
            {
                continue;
            }

            yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.conn002", $"Pin '{pin}' has {count} wires; consider a splice.")
            {
                Subjects = ValueList.From([$"device:{device.Id}:pin:{pin.Local}"]),
            };
        }
    }
}
