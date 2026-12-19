// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Reports;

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
            // ADR 0023 §8: a channel is an I/O function; its kind is its block's, its load the one the project gave it.
            foreach (var channel in DeviceIo.Of(doc, context.Catalog, device).Where(c => c.Load is not null && c.Pins.Count > 0))
            {
                var badFunction = channel.Kind switch
                {
                    IoKind.HighSideOut => PinRole.Power,
                    IoKind.LowSideOut => PinRole.Ground,
                    _ => (PinRole?)null,
                };
                if (badFunction is not { } function)
                {
                    continue;
                }

                if (FarEndHasFunction(doc, context.Catalog, nets, device.Id, channel.Pins[0], channel.Load, function))
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec004",
                        DrcText.Of("elec004", device.Tag, channel.Pins[0], ReportText.KindName(channel.Kind, CultureInfo.CurrentUICulture), function))
                    {
                        Subjects = ValueList.From([$"device:{device.Id}:function:{channel.Function}"]),
                    };
                }
            }
        }
    }

    private static bool FarEndHasFunction(
        ProjectDocument doc, IPartCatalog catalog, NetSet nets,
        DeviceId ecuDevice, LocalPinRef ecuPin, DeviceId? loadDeviceId, PinRole badFunction)
    {
        if (loadDeviceId is not { } loadId
            || !doc.Devices.TryGetValue(loadId, out var loadDevice)
            || !DeviceParts.TryMain(doc, catalog, loadDevice, out var loadPart))
        {
            return false;
        }

        var ecuNet = nets.TryGetByPin(new PinRef(ecuDevice, ecuPin));
        foreach (var pin in DevicePins.Of(loadDevice, loadPart))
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

    private static bool HasFunction(ProjectDocument doc, IPartCatalog catalog, PinRef pin, PinRole function) =>
        doc.Devices.TryGetValue(pin.Device, out var device)
        && DeviceParts.TryMain(doc, catalog, device, out var part)
        && PartPins.FindPinDef(part, pin.Local)?.Role == function;
}
