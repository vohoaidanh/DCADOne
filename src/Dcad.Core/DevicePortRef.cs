// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>A port of a device; identifies the device's harness-side connector.</summary>
public readonly record struct DevicePortRef(DeviceId Device, string Port) : IComparable<DevicePortRef>
{
    public static bool operator <(DevicePortRef left, DevicePortRef right) => left.CompareTo(right) < 0;

    public static bool operator <=(DevicePortRef left, DevicePortRef right) => left.CompareTo(right) <= 0;

    public static bool operator >(DevicePortRef left, DevicePortRef right) => left.CompareTo(right) > 0;

    public static bool operator >=(DevicePortRef left, DevicePortRef right) => left.CompareTo(right) >= 0;

    public int CompareTo(DevicePortRef other)
    {
        var device = Device.CompareTo(other.Device);
        return device != 0 ? device : string.CompareOrdinal(Port, other.Port);
    }

    public override string ToString() => $"{Device}:{Port}";
}
