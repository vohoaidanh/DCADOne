// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>
/// Identifies a library part as <c>manufacturer/mpn</c>. Always lower case; each half uses only
/// <c>a-z 0-9 . _ - +</c> so it can be used as a file path.
/// </summary>
public readonly record struct PartId : IComparable<PartId>
{
    private readonly string? _value;

    private PartId(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public string Manufacturer => Value.Length == 0 ? string.Empty : Value[..Value.IndexOf('/', StringComparison.Ordinal)];

    public string Mpn => Value.Length == 0 ? string.Empty : Value[(Value.IndexOf('/', StringComparison.Ordinal) + 1)..];

    public static PartId Parse(string text) =>
        TryParse(text, out var id)
            ? id
            : throw new FormatException($"'{text}' is not a valid part id (expected 'manufacturer/mpn').");

    public static bool TryParse(string? text, out PartId id)
    {
        id = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = text.Trim().ToLowerInvariant();
        var slash = normalized.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash == normalized.Length - 1 || normalized.IndexOf('/', slash + 1) >= 0)
        {
            return false;
        }

        foreach (var c in normalized)
        {
            if (c != '/' && !IsAllowed(c))
            {
                return false;
            }
        }

        id = new PartId(normalized);
        return true;
    }

    public static bool operator <(PartId left, PartId right) => left.CompareTo(right) < 0;

    public static bool operator <=(PartId left, PartId right) => left.CompareTo(right) <= 0;

    public static bool operator >(PartId left, PartId right) => left.CompareTo(right) > 0;

    public static bool operator >=(PartId left, PartId right) => left.CompareTo(right) >= 0;

    public int CompareTo(PartId other) => string.CompareOrdinal(Value, other.Value);

    public override string ToString() => Value;

    private static bool IsAllowed(char c) =>
        c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_' or '-' or '+';
}
