// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Catalog;

/// <summary>
/// LB-05's search: every term must match. A plain term is looked for in MPN, maker, id, description, category, value,
/// attribute values, keywords and names; <c>key:value</c> matches one field - <c>cat:</c>, <c>maker:</c>, <c>pins:</c>
/// (with <c>&gt;=</c>, <c>&lt;=</c>, <c>&gt;</c>, <c>&lt;</c>), <c>source:</c>, <c>value:</c>, <c>symbol:</c> (a part mapping that
/// symbol), <c>id:</c>, <c>status:</c> (complete, partial, draft) and <c>is:attention</c> (partial or draft,
/// D-100). An unknown key is searched as plain text. Plain C#.
/// </summary>
public sealed class LibraryQuery
{
    private readonly Func<LibraryEntry, LibraryIndex, bool>[] _terms;

    private LibraryQuery(Func<LibraryEntry, LibraryIndex, bool>[] terms) => _terms = terms;

    public static LibraryQuery None { get; } = new([]);

    public bool IsEmpty => _terms.Length == 0;

    public static LibraryQuery Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return None;
        }

        return new LibraryQuery([.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Term)]);
    }

    public bool Matches(LibraryEntry entry, LibraryIndex index)
    {
        ArgumentNullException.ThrowIfNull(entry);
        foreach (var term in _terms)
        {
            if (!term(entry, index))
            {
                return false;
            }
        }

        return true;
    }

    private static Func<LibraryEntry, LibraryIndex, bool> Term(string term)
    {
        var lower = term.ToLowerInvariant();
        var colon = lower.IndexOf(':', StringComparison.Ordinal);
        if (colon > 0 && colon < lower.Length - 1)
        {
            var value = lower[(colon + 1)..];
            switch (lower[..colon])
            {
                case "cat":
                    return (e, _) => e.Category is { } c && (c.Contains(value, StringComparison.OrdinalIgnoreCase)
                        || e.CategoryName.Contains(value, StringComparison.OrdinalIgnoreCase));
                case "maker":
                    return (e, _) => e.Maker.Contains(value, StringComparison.OrdinalIgnoreCase);
                case "source":
                    return (e, index) => index.SourceName(e.SourceId).Contains(value, StringComparison.OrdinalIgnoreCase)
                        || e.SourceId.Contains(value, StringComparison.OrdinalIgnoreCase);
                case "value":
                    return (e, _) => e.Value.Contains(value, StringComparison.OrdinalIgnoreCase);
                case "id":
                    return (e, _) => e.Id.Contains(value, StringComparison.OrdinalIgnoreCase);
                case "symbol":
                    return (e, _) => e.DrawnBy.Any(s => s.Contains(value, StringComparison.OrdinalIgnoreCase))
                        || (e.Symbol is not null && e.Id.Contains(value, StringComparison.OrdinalIgnoreCase));
                case "pins":
                    return Pins(value);
                case "status":
                    return (e, _) => e.Status.ToString().StartsWith(value, StringComparison.OrdinalIgnoreCase);
                case "is" when value == "attention":
                    return (e, _) => e.Status is EntryStatus.Partial or EntryStatus.Draft;
                case "is" when value == "moved":
                    return (e, _) => e.PlacedBy is not null;
                case "is" when value == "hidden":
                    return (e, _) => e.IsHiddenInInsert;
                default:
                    break;
            }
        }

        return (e, _) => e.Text.Contains(lower, StringComparison.Ordinal);
    }

    private static Func<LibraryEntry, LibraryIndex, bool> Pins(string value)
    {
        var op = value.StartsWith(">=", StringComparison.Ordinal) ? ">=" : value.StartsWith("<=", StringComparison.Ordinal) ? "<="
            : value.StartsWith('>') ? ">" : value.StartsWith('<') ? "<" : "=";
        var number = op == "=" ? value : value[op.Length..];
        if (!int.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
        {
            return (_, _) => false;
        }

        return op switch
        {
            ">=" => (e, _) => e.Pins >= n,
            "<=" => (e, _) => e.Pins <= n,
            ">" => (e, _) => e.Pins > n,
            "<" => (e, _) => e.Pins < n,
            _ => (e, _) => e.Pins == n,
        };
    }
}
