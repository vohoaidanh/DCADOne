// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// BUS003 (Info): a pin configured as a Can/CanFd/Lin channel is not a member of any defined network
/// (docs/06 section 8; network membership inference, docs/04-domain-model.md section 9.4).
/// </summary>
public sealed class Bus003NetworkMemberMissing : IDrcRule
{
    public string Id => "BUS003";

    private static readonly IoKind[] BusKinds = [IoKind.Can, IoKind.CanFd, IoKind.Lin];

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        var memberPins = doc.Networks.Values
            .SelectMany(n => n.Members)
            .SelectMany(m => m.Low is { } low ? new[] { new PinRef(m.Device, m.High), new PinRef(m.Device, low) } : [new PinRef(m.Device, m.High)])
            .ToHashSet();

        foreach (var device in doc.Devices.Values)
        {
            if (!PartResolver.TryResolve(doc, context.Catalog, device.PartId, out var part))
            {
                continue;
            }

            foreach (var pin in PartPins.Enumerate(part, device.DynamicPinCount))
            {
                var kind = EffectiveKind(device, part, pin);
                if (kind is not { } k || !BusKinds.Contains(k))
                {
                    continue;
                }

                var pinRef = new PinRef(device.Id, pin);
                if (!memberPins.Contains(pinRef))
                {
                    yield return new DrcIssue(Id, DrcSeverity.Info, "drc.bus003",
                        $"Pin '{pinRef}' is configured as {k} but is not a member of any defined network.")
                    {
                        Subjects = ValueList.From([$"device:{device.Id}:pin:{pin}"]),
                    };
                }
            }
        }
    }

    private static IoKind? EffectiveKind(Device device, Part part, LocalPinRef pin) =>
        device.IoAssignments.TryGetValue(pin, out var assignment) ? assignment.ConfiguredKind : PartPins.FindPinDef(part, pin)?.Io?.Kind;
}
