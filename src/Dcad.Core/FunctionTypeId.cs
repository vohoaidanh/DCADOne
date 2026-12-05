// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>
/// ADR 0023 §2: identifies a function type as <c>namespace/name</c> (<c>dcad/coil</c>, <c>dcad/contact-co</c>). Always lower
/// case; each half is letters, digits, <c>.</c>, <c>_</c> or <c>-</c>, as a <see cref="SymbolRef"/>.
/// </summary>
public readonly record struct FunctionTypeId : IComparable<FunctionTypeId>
{
    private readonly string? _value;

    private FunctionTypeId(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public string Namespace => Value.Length == 0 ? string.Empty : Value[..Value.IndexOf('/', StringComparison.Ordinal)];

    public string Id => Value.Length == 0 ? string.Empty : Value[(Value.IndexOf('/', StringComparison.Ordinal) + 1)..];

    public static FunctionTypeId Parse(string text) =>
        TryParse(text, out var type)
            ? type
            : throw new FormatException($"'{text}' is not a valid function type id (expected 'namespace/id').");

    public static bool TryParse(string? text, out FunctionTypeId type)
    {
        type = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash == text.Length - 1 || !IsSegment(text.AsSpan(0, slash)) || !IsSegment(text.AsSpan(slash + 1)))
        {
            return false;
        }

        type = new FunctionTypeId(text);
        return true;
    }

    public static bool operator <(FunctionTypeId left, FunctionTypeId right) => left.CompareTo(right) < 0;

    public static bool operator <=(FunctionTypeId left, FunctionTypeId right) => left.CompareTo(right) <= 0;

    public static bool operator >(FunctionTypeId left, FunctionTypeId right) => left.CompareTo(right) > 0;

    public static bool operator >=(FunctionTypeId left, FunctionTypeId right) => left.CompareTo(right) >= 0;

    public int CompareTo(FunctionTypeId other) => string.CompareOrdinal(Value, other.Value);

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
