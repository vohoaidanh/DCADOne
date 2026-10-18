// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>A pin of a part, addressed by port and pin id (e.g. <c>X1.23</c>).</summary>
public readonly record struct LocalPinRef(string Port, string Pin) : IComparable<LocalPinRef>
{
    public static bool operator <(LocalPinRef left, LocalPinRef right) => left.CompareTo(right) < 0;

    public static bool operator <=(LocalPinRef left, LocalPinRef right) => left.CompareTo(right) <= 0;

    public static bool operator >(LocalPinRef left, LocalPinRef right) => left.CompareTo(right) > 0;

    public static bool operator >=(LocalPinRef left, LocalPinRef right) => left.CompareTo(right) >= 0;

    public int CompareTo(LocalPinRef other)
    {
        var port = string.CompareOrdinal(Port, other.Port);
        return port != 0 ? port : string.CompareOrdinal(Pin, other.Pin);
    }

    public override string ToString() => $"{Port}.{Pin}";
}
