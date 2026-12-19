// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>BUS002 (Warning): CAN_H / CAN_L not routed as a twisted pair or cable pair (docs/06 section 8).</summary>
public sealed class Bus002CanPairNotTwisted : IDrcRule
{
    public string Id => "BUS002";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var network in doc.Networks.Values.Where(n => n.Kind is BusKind.Can or BusKind.CanFd))
        {
            foreach (var member in network.Members.Where(m => m.Low is not null))
            {
                var high = FirstWire(doc, new PinRef(member.Device, member.High));
                var low = FirstWire(doc, new PinRef(member.Device, member.Low!.Value));
                if (high is null || low is null)
                {
                    continue;
                }

                var pairedByTwist = high.TwistGroup is { Length: > 0 } && high.TwistGroup == low.TwistGroup;
                var pairedByCable = high.CableId is { } cableId && cableId == low.CableId;
                if (!pairedByTwist && !pairedByCable)
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.bus002",
                        DrcText.Of("bus002", network.Name, context.Document.Devices.TryGetValue(member.Device, out var at) ? at.Tag : "?"))
                    {
                        Subjects = ValueList.From([$"network:{network.Id}"]),
                    };
                }
            }
        }
    }

    private static Wire? FirstWire(ProjectDocument doc, PinRef pin) => doc.Wires.Values.FirstOrDefault(w => w.A == pin || w.B == pin);
}
