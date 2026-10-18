// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>CONN001 (Warning): a pin whose Function is not NotConnected has no wire (docs/06 section 8).</summary>
public sealed class Conn001UnconnectedPin : IDrcRule
{
    public string Id => "CONN001";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var device in doc.Devices.Values)
        {
            if (!PartResolver.TryResolve(doc, context.Catalog, device.PartId, out var part))
            {
                continue;
            }

            foreach (var pin in PartPins.Enumerate(part, device.DynamicPinCount))
            {
                var def = PartPins.FindPinDef(part, pin);
                if (def is null || def.Function == PinFunction.NotConnected)
                {
                    continue;
                }

                var pinRef = new PinRef(device.Id, pin);
                if (context.Derived.Nets.TryGetByPin(pinRef) is null)
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.conn001", $"Pin '{pinRef}' has no wire.")
                    {
                        Subjects = ValueList.From([$"device:{device.Id}:pin:{pin}"]),
                    };
                }
            }
        }
    }
}
