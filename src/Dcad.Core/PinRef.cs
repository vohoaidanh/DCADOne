// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>The only way to reference a connection point: a device plus a port and pin of its part.</summary>
public readonly record struct PinRef(DeviceId Device, string Port, string Pin) : IComparable<PinRef>
{
    public PinRef(DeviceId device, LocalPinRef pin)
        : this(device, pin.Port, pin.Pin)
    {
    }

    public LocalPinRef Local => new(Port, Pin);

    public static bool operator <(PinRef left, PinRef right) => left.CompareTo(right) < 0;

    public static bool operator <=(PinRef left, PinRef right) => left.CompareTo(right) <= 0;

    public static bool operator >(PinRef left, PinRef right) => left.CompareTo(right) > 0;

    public static bool operator >=(PinRef left, PinRef right) => left.CompareTo(right) >= 0;

    public int CompareTo(PinRef other)
    {
        var device = Device.CompareTo(other.Device);
        return device != 0 ? device : Local.CompareTo(other.Local);
    }

    public override string ToString() => $"{Device}:{Port}.{Pin}";
}
