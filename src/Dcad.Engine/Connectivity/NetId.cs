// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Engine.Connectivity;

/// <summary>
/// Identifies a Net: a hash of its sorted member pins, stable across runs
/// (docs/06-harness-engine.md section 1). Never persisted.
/// </summary>
public readonly record struct NetId(string Value) : IComparable<NetId>
{
    public static bool operator <(NetId left, NetId right) => left.CompareTo(right) < 0;

    public static bool operator <=(NetId left, NetId right) => left.CompareTo(right) <= 0;

    public static bool operator >(NetId left, NetId right) => left.CompareTo(right) > 0;

    public static bool operator >=(NetId left, NetId right) => left.CompareTo(right) >= 0;

    public int CompareTo(NetId other) => string.CompareOrdinal(Value, other.Value);

    public override string ToString() => Value;
}
