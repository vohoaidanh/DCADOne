// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

namespace Dcad.Core.Library;

/// <summary>Pin enumeration and internal links of a part, including dynamic ports.</summary>
public static class PartPins
{
    /// <summary>All pins of the part; dynamic ports contribute pins <c>1..dynamicPinCount</c>.</summary>
    public static IEnumerable<LocalPinRef> Enumerate(Part part, int dynamicPinCount)
    {
        ArgumentNullException.ThrowIfNull(part);
        foreach (var port in part.ConnectionPoints)
        {
            if (port.IsDynamic)
            {
                for (var i = 1; i <= dynamicPinCount; i++)
                {
                    yield return new LocalPinRef(port.Id, DynamicPinId(i));
                }
            }
            else
            {
                foreach (var pin in port.Pins)
                {
                    yield return new LocalPinRef(port.Id, pin.Id);
                }
            }
        }
    }

    /// <summary>The pins the part declares (not those of a dynamic port), each with its definition, in port order.</summary>
    public static IEnumerable<(LocalPinRef Pin, PinDef Definition)> Fixed(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.ConnectionPoints.Where(p => !p.IsDynamic).SelectMany(p => p.Pins.Select(pin => (new LocalPinRef(p.Id, pin.Id), pin)));
    }

    /// <summary>How many ports the part has (a pin is written <c>port.pin</c> when there are several).</summary>
    public static int PortCount(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.ConnectionPoints.Count;
    }

    public static bool Contains(Part part, LocalPinRef pin, int dynamicPinCount)
    {
        ArgumentNullException.ThrowIfNull(part);
        var port = part.FindPort(pin.Port);
        if (port is null)
        {
            return false;
        }

        if (!port.IsDynamic)
        {
            return port.Pins.Any(p => p.Id == pin.Pin);
        }

        return int.TryParse(pin.Pin, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
               && index >= 1
               && index <= dynamicPinCount
               && pin.Pin == DynamicPinId(index);
    }

    /// <summary>The declared pin definition, or null for dynamic or unknown pins.</summary>
    public static PinDef? FindPinDef(Part part, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.FindPort(pin.Port)?.Pins.FirstOrDefault(p => p.Id == pin.Pin);
    }

    /// <summary>Declared links plus the links implied by <see cref="Part.DynamicLinks"/>.</summary>
    public static IEnumerable<InternalLink> EffectiveInternalLinks(Part part, int dynamicPinCount)
    {
        ArgumentNullException.ThrowIfNull(part);
        foreach (var link in part.InternalLinks)
        {
            yield return link;
        }

        var dynamicPorts = part.ConnectionPoints.Where(p => p.IsDynamic).ToList();
        switch (part.DynamicLinks)
        {
            case DynamicLinkRule.ShortWithinPort:
                foreach (var port in dynamicPorts)
                {
                    for (var i = 2; i <= dynamicPinCount; i++)
                    {
                        yield return new InternalLink(new(port.Id, DynamicPinId(1)), new(port.Id, DynamicPinId(i)), InternalLinkKind.Short);
                    }
                }

                break;
            case DynamicLinkRule.ShortAcrossPortsByIndex when dynamicPorts.Count >= 2:
                for (var i = 1; i <= dynamicPinCount; i++)
                {
                    yield return new InternalLink(new(dynamicPorts[0].Id, DynamicPinId(i)), new(dynamicPorts[1].Id, DynamicPinId(i)), InternalLinkKind.Short);
                }

                break;
        }
    }

    public static string DynamicPinId(int index) => index.ToString(CultureInfo.InvariantCulture);
}
