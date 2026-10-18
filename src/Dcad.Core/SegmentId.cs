// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>Identifies a topology segment. Wraps a UUID v7; never shown to users.</summary>
public readonly record struct SegmentId(Guid Value) : IComparable<SegmentId>
{
    /// <summary>Creates a new UUID v7 id (ordered by creation time to the millisecond).</summary>
    public static SegmentId New() => new(Guid.CreateVersion7());

    public static SegmentId Parse(string text) => new(Guid.Parse(text));

    public static bool operator <(SegmentId left, SegmentId right) => left.CompareTo(right) < 0;

    public static bool operator <=(SegmentId left, SegmentId right) => left.CompareTo(right) <= 0;

    public static bool operator >(SegmentId left, SegmentId right) => left.CompareTo(right) > 0;

    public static bool operator >=(SegmentId left, SegmentId right) => left.CompareTo(right) >= 0;

    public int CompareTo(SegmentId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString("D");
}
