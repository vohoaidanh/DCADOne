// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>
/// Identifies a library symbol as <c>namespace/id</c> (<c>dcad.iec/relay-coil</c>). Always lower case; each half
/// uses only <c>a-z 0-9 . _ -</c> so it can be used as a file path.
/// </summary>
public readonly record struct SymbolRef : IComparable<SymbolRef>
{
    private readonly string? _value;

    private SymbolRef(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public string Namespace => Value.Length == 0 ? string.Empty : Value[..Value.IndexOf('/', StringComparison.Ordinal)];

    public string Id => Value.Length == 0 ? string.Empty : Value[(Value.IndexOf('/', StringComparison.Ordinal) + 1)..];

    public static SymbolRef Parse(string text) =>
        TryParse(text, out var symbol)
            ? symbol
            : throw new FormatException($"'{text}' is not a valid symbol reference (expected 'namespace/id').");

    public static bool TryParse(string? text, out SymbolRef symbol)
    {
        symbol = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash == text.Length - 1 || !IsSegment(text.AsSpan(0, slash)) || !IsSegment(text.AsSpan(slash + 1)))
        {
            return false;
        }

        symbol = new SymbolRef(text);
        return true;
    }

    public static bool operator <(SymbolRef left, SymbolRef right) => left.CompareTo(right) < 0;

    public static bool operator <=(SymbolRef left, SymbolRef right) => left.CompareTo(right) <= 0;

    public static bool operator >(SymbolRef left, SymbolRef right) => left.CompareTo(right) > 0;

    public static bool operator >=(SymbolRef left, SymbolRef right) => left.CompareTo(right) >= 0;

    public int CompareTo(SymbolRef other) => string.CompareOrdinal(Value, other.Value);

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
