// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>Identifies a schematic sheet. Wraps a UUID v7; never shown to users.</summary>
public readonly record struct SheetId(Guid Value) : IComparable<SheetId>
{
    /// <summary>Creates a new UUID v7 id (ordered by creation time to the millisecond).</summary>
    public static SheetId New() => new(Guid.CreateVersion7());

    public static SheetId Parse(string text) => new(Guid.Parse(text));

    public static bool operator <(SheetId left, SheetId right) => left.CompareTo(right) < 0;

    public static bool operator <=(SheetId left, SheetId right) => left.CompareTo(right) <= 0;

    public static bool operator >(SheetId left, SheetId right) => left.CompareTo(right) > 0;

    public static bool operator >=(SheetId left, SheetId right) => left.CompareTo(right) >= 0;

    public int CompareTo(SheetId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString("D");
}
