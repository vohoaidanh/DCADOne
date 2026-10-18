// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// ELEC004 (Warning): channel kind mismatch, e.g. a low-side output whose load far end also reaches
/// ground, or a high-side output whose load far end also reaches power (docs/06 section 8).
/// </summary>
public sealed class Elec004ChannelKindMismatch : IDrcRule
{
    public string Id => "ELEC004";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        var nets = context.Derived.Nets;
        foreach (var device in doc.Devices.Values)
        {
            if (!PartResolver.TryResolve(doc, context.Catalog, device.PartId, out _))
            {
                continue;
            }

            foreach (var assignment in device.IoAssignments.Values)
            {
                var badFunction = assignment.ConfiguredKind switch
                {
                    IoKind.HighSideOut => PinFunction.Power,
                    IoKind.LowSideOut => PinFunction.Ground,
                    _ => (PinFunction?)null,
                };
                if (badFunction is not { } function)
                {
                    continue;
                }

                if (FarEndHasFunction(doc, context.Catalog, nets, device.Id, assignment.Pin, assignment.LoadDeviceId, function))
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec004",
                        $"Device '{device.Tag}' pin '{assignment.Pin}' is {assignment.ConfiguredKind}, but the load far end also reaches a {function} pin.")
                    {
                        Subjects = ValueList.From([$"device:{device.Id}:io:{assignment.Pin}"]),
                    };
                }
            }
        }
    }

    private static bool FarEndHasFunction(
        ProjectDocument doc, IPartCatalog catalog, NetSet nets,
        DeviceId ecuDevice, LocalPinRef ecuPin, DeviceId? loadDeviceId, PinFunction badFunction)
    {
        if (loadDeviceId is not { } loadId
            || !doc.Devices.TryGetValue(loadId, out var loadDevice)
            || !PartResolver.TryResolve(doc, catalog, loadDevice.PartId, out var loadPart))
        {
            return false;
        }

        var ecuNet = nets.TryGetByPin(new PinRef(ecuDevice, ecuPin));
        foreach (var pin in PartPins.Enumerate(loadPart, loadDevice.DynamicPinCount))
        {
            var net = nets.TryGetByPin(new PinRef(loadId, pin));
            if (net is null || (ecuNet is not null && net.Id == ecuNet.Id))
            {
                continue;
            }

            if (net.Members.Any(m => HasFunction(doc, catalog, m, badFunction)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasFunction(ProjectDocument doc, IPartCatalog catalog, PinRef pin, PinFunction function) =>
        doc.Devices.TryGetValue(pin.Device, out var device)
        && PartResolver.TryResolve(doc, catalog, device.PartId, out var part)
        && PartPins.FindPinDef(part, pin.Local)?.Function == function;
}
