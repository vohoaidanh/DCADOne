// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

namespace Dcad.Core.Library;

/// <summary>
/// What a symbol's id and its neighbours say of it, stored nowhere (CR-39, CR-42). The one place for it: the Insert dialog and
/// the Library page show the same standard and the same letter.
/// </summary>
public static class SymbolFacts
{
    /// <summary>The standard dcad's own symbols follow (docs/16-drawing-standard.md §1); null for any other, which says none.</summary>
    public static string? StandardOf(SymbolRef id) =>
        id.Value.StartsWith("dcad.iec/", StringComparison.Ordinal) ? "IEC 60617" : null;

    /// <summary>
    /// The symbols that draw one function type are its variants: A, B, C in the order of their ids. Give every symbol, hidden ones
    /// too, so that a symbol keeps its letter. One with no type is A.
    /// </summary>
    public static IReadOnlyDictionary<SymbolRef, string> Variants(IEnumerable<LibrarySymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        var letters = new Dictionary<SymbolRef, string>();
        foreach (var type in symbols.DistinctBy(s => s.Id).GroupBy(s => s.Function))
        {
            var index = 0;
            foreach (var symbol in type.OrderBy(s => s.Id.Value, StringComparer.Ordinal))
            {
                letters[symbol.Id] = type.Key is null ? "A" : Letter(index++);
            }
        }

        return letters;
    }

    private static string Letter(int index) =>
        index < 26 ? ((char)('A' + index)).ToString() : (index + 1).ToString(CultureInfo.InvariantCulture);
}
