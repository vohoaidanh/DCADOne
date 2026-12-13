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

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// ELEC005 (Warning): wire CSA below the rating of a fuse found one hop upstream in the net path
/// (docs/06 section 8); the rating is the fuse block's value on the device's function, else the part's pins (P7). Ampacity is approximated by a small built-in table (open-questions.md);
/// dcad does not yet model wire ampacity as a part attribute.
/// </summary>
public sealed class Elec005CsaBelowFuseRating : IDrcRule
{
    public string Id => "ELEC005";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        var nets = context.Derived.Nets;
        var fuseLinks = BuildFuseLinks(doc, context.Catalog, nets);

        foreach (var wire in doc.Wires.Values)
        {
            var net = nets.TryGetByWire(wire.Id);
            if (net is null)
            {
                continue;
            }

            var ampacity = AmpacityA(wire.CsaMm2);
            foreach (var link in fuseLinks)
            {
                var isProtectedNet = link.UpstreamNet is { } upstream
                    ? (net.Id != upstream && (link.NetA == net.Id || link.NetB == net.Id))
                    : (link.NetA == net.Id || link.NetB == net.Id);

                if (isProtectedNet && ampacity < link.RatingA)
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec005",
                        $"Wire '{wire.Number}' ({wire.CsaMm2} mm2, ~{ampacity} A) is below the rating of fuse '{link.DeviceTag}' ({link.RatingA} A) found upstream.")
                    {
                        Subjects = ValueList.From([$"wire:{wire.Id}"]),
                    };
                }
            }
        }
    }

    private static List<FuseLink> BuildFuseLinks(ProjectDocument doc, IPartCatalog catalog, NetSet nets)
    {
        var result = new List<FuseLink>();
        foreach (var device in doc.Devices.Values)
        {
            if (!DeviceParts.TryBody(doc, catalog, device, out var part))
            {
                continue;
            }

            foreach (var link in DevicePins.Links(doc, catalog, device, part).Where(l => l.Kind == InternalLinkKind.Fuse))
            {
                var netA = nets.TryGetByPin(new PinRef(device.Id, link.A));
                var netB = nets.TryGetByPin(new PinRef(device.Id, link.B));
                if (netA is null || netB is null || netA.Id == netB.Id)
                {
                    continue;
                }

                var rating = BlockRating(doc, catalog, device, link) ?? FuseRating(part, link);
                if (rating is { } ratingA)
                {
                    var aIsSource = IsPowerSourceNet(doc, catalog, netA);
                    var bIsSource = IsPowerSourceNet(doc, catalog, netB);
                    NetId? upstream = aIsSource && !bIsSource ? netA.Id : bIsSource && !aIsSource ? netB.Id : null;
                    result.Add(new FuseLink(netA.Id, netB.Id, ratingA, device.Tag, upstream));
                }
            }
        }

        return result;
    }

    private static bool IsPowerSourceNet(ProjectDocument doc, IPartCatalog catalog, Net net)
    {
        foreach (var pinRef in net.Members)
        {
            if (!doc.Devices.TryGetValue(pinRef.Device, out var dev))
            {
                continue;
            }

            if (!DeviceParts.TryBody(doc, catalog, dev, out var part))
            {
                continue;
            }

            // P7: a battery part, or a function of a source block (a battery, an alternator) holding the pin.
            if (part.Group == ProductGroupId.Battery
                || dev.Functions.Values.Any(f => f.Points.Values.Contains(pinRef.Local)
                    && FunctionTypes.TryFind(doc, catalog, f.Type, out var block) && block.Group == "source"))
            {
                return true;
            }

            var pinDef = PartPins.FindPinDef(part, pinRef.Local);
            if (pinDef is { Role: PinRole.Power, Direction: PinDirection.Out })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// P7 (ADR 0023 §8): the rating of the device's function whose fuse block links the two pins - its own value, else its part
    /// function's (<see cref="DeviceProperties.Stored"/>), in amperes; null when no such function has one.
    /// </summary>
    private static double? BlockRating(ProjectDocument doc, IPartCatalog catalog, Device device, InternalLink link)
    {
        foreach (var (id, function) in device.Functions)
        {
            if (function.Points.Values.Contains(link.A) && function.Points.Values.Contains(link.B)
                && FunctionTypes.TryFind(doc, catalog, function.Type, out var block) && block.Links.Any(l => l.Kind == InternalLinkKind.Fuse)
                && DeviceProperties.Stored(doc, catalog, device, id, RatingKey) is { } text
                && double.TryParse(text, CultureInfo.InvariantCulture, out var rating))
            {
                return rating;
            }
        }

        return null;
    }

    private const string RatingKey = "rating";

    private static double? FuseRating(Part part, InternalLink link)
    {
        var a = PartPins.FindPinDef(part, link.A)?.MaxCurrentA;
        var b = PartPins.FindPinDef(part, link.B)?.MaxCurrentA;
        if (a is { } ratingA)
        {
            return ratingA;
        }

        if (b is { } ratingB)
        {
            return ratingB;
        }

        return PartAttributes.Stored(part, "ratingA") is { } text && double.TryParse(text, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }

    private static double AmpacityA(double csaMm2) => csaMm2 switch
    {
        <= 0.35 => 8,
        <= 0.5 => 11,
        <= 0.75 => 15,
        <= 1.0 => 17,
        <= 1.5 => 22,
        <= 2.5 => 30,
        <= 4.0 => 40,
        <= 6.0 => 55,
        _ => 55 + ((csaMm2 - 6.0) * 7),
    };

    private sealed record FuseLink(Dcad.Engine.Connectivity.NetId NetA, Dcad.Engine.Connectivity.NetId NetB, double RatingA, string DeviceTag, Dcad.Engine.Connectivity.NetId? UpstreamNet);
}
