// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>
/// CR-40: identifies a symbol group as <c>namespace/name</c> (<c>dcad/protection</c>, <c>acme/power-box</c>). A stable key, not
/// a path: where the group stands is <see cref="Library.SymbolGroup.Parent"/>, so it can move or be renamed and keep its id.
/// </summary>
public readonly record struct SymbolGroupId : IComparable<SymbolGroupId>
{
    private readonly string? _value;

    private SymbolGroupId(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public string Namespace => Value.Length == 0 ? string.Empty : Value[..Value.IndexOf('/', StringComparison.Ordinal)];

    public string Id => Value.Length == 0 ? string.Empty : Value[(Value.IndexOf('/', StringComparison.Ordinal) + 1)..];

    public static SymbolGroupId Parse(string text) =>
        TryParse(text, out var group)
            ? group
            : throw new FormatException($"'{text}' is not a valid symbol group id (expected 'namespace/id').");

    public static bool TryParse(string? text, out SymbolGroupId group)
    {
        group = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash == text.Length - 1 || !IsSegment(text.AsSpan(0, slash)) || !IsSegment(text.AsSpan(slash + 1)))
        {
            return false;
        }

        group = new SymbolGroupId(text);
        return true;
    }

    public static bool operator <(SymbolGroupId left, SymbolGroupId right) => left.CompareTo(right) < 0;

    public static bool operator <=(SymbolGroupId left, SymbolGroupId right) => left.CompareTo(right) <= 0;

    public static bool operator >(SymbolGroupId left, SymbolGroupId right) => left.CompareTo(right) > 0;

    public static bool operator >=(SymbolGroupId left, SymbolGroupId right) => left.CompareTo(right) >= 0;

    public int CompareTo(SymbolGroupId other) => string.CompareOrdinal(Value, other.Value);

    public override string ToString() => Value;

    private static bool IsSegment(ReadOnlySpan<char> segment)
    {
        foreach (var c in segment)
        {
            if (!(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-'))
            {
                return false;
            }
        }

        return segment[0] is not ('.' or '-') && segment[^1] is not ('.' or '-');
    }
}
