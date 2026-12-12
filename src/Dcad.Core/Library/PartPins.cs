// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>The pins of a part and its own bridges (<see cref="Part.InternalLinks"/>).</summary>
public static class PartPins
{
    /// <summary>All pins of the part, in port order.</summary>
    public static IEnumerable<LocalPinRef> Enumerate(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.ConnectionPoints.SelectMany(port => port.Pins.Select(pin => new LocalPinRef(port.Id, pin.Id)));
    }

    /// <summary>The pins the part declares, each with its definition, in port order.</summary>
    public static IEnumerable<(LocalPinRef Pin, PinDef Definition)> Fixed(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.ConnectionPoints.SelectMany(p => p.Pins.Select(pin => (new LocalPinRef(p.Id, pin.Id), pin)));
    }

    /// <summary>How many ports the part has (a pin is written <c>port.pin</c> when there are several).</summary>
    public static int PortCount(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.ConnectionPoints.Count;
    }

    public static bool Contains(Part part, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.FindPort(pin.Port) is { } port && port.Pins.Any(p => p.Id == pin.Pin);
    }

    /// <summary>The declared pin definition, or null for an unknown pin.</summary>
    public static PinDef? FindPinDef(Part part, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.FindPort(pin.Port)?.Pins.FirstOrDefault(p => p.Id == pin.Pin);
    }
}
