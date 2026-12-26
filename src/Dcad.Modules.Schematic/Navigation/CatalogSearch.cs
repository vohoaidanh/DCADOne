// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>What a search finds, the likeliest first (CR-55): "lamp" is the Lamp before the Dual lamp. One rule for the palette and
/// the Insert dialog.</summary>
public static class CatalogSearch
{
    public static string[] Terms(string? text) =>
        (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>The rows every word of <paramref name="text"/> matches; those of one rank keep their order.</summary>
    public static IEnumerable<CatalogRow> Find(IEnumerable<CatalogRow> rows, string? text)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var terms = Terms(text);
        return terms.Length == 0 ? rows : rows.Where(r => terms.All(t => Matches(r, t))).OrderBy(r => Rank(r.Title, terms));
    }

    /// <summary>A real part is found by what it is too: "lamp" finds the work lights, whose numbers and descriptions do not say it.</summary>
    private static bool Matches(CatalogRow row, string term) =>
        row.Matches(term) || (row.IsRealPart && row.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase));

    /// <summary>0 = the name itself, 1 = it begins so, 2 = a word of it begins so, 3 = somewhere else (a keyword, the description).</summary>
    private static int Rank(string title, string[] terms)
    {
        var words = string.Join(' ', terms);
        return string.Equals(title, words, StringComparison.OrdinalIgnoreCase) ? 0
            : title.StartsWith(words, StringComparison.OrdinalIgnoreCase) ? 1
            : terms.All(t => title.Split(' ', '-', ',', '(').Any(w => w.StartsWith(t, StringComparison.OrdinalIgnoreCase))) ? 2
            : 3;
    }
}
