// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>The pages a range names, or why it names none: a page number the project lacks, or a part that is not a
/// number or <c>a-b</c>.</summary>
public sealed record PageRangeResult(IReadOnlyList<SheetId> Sheets, int? MissingPage = null, string? BadPart = null)
{
    public bool IsValid => MissingPage is null && BadPart is null;
}

/// <summary>
/// RP-01 page ranges: page numbers and <c>a-b</c>, separated by commas (<c>1-3, 5</c>), by page number - never by
/// position. The result is in page-number order, each page once.
/// </summary>
public static class PageRanges
{
    /// <summary>Every page of <paramref name="document"/> in page-number order.</summary>
    public static IReadOnlyList<SheetId> All(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. document.Sheets.Values.OrderBy(s => s.Number).ThenBy(s => s.Id).Select(s => s.Id)];
    }

    public static PageRangeResult Parse(string? text, ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var byNumber = document.Sheets.Values.GroupBy(s => s.Number).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Id).Select(s => s.Id).ToList());
        var numbers = new SortedSet<int>();
        foreach (var raw in (text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var dash = raw.IndexOf('-', 1);
            int first, last;
            if (dash < 0)
            {
                if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out first))
                {
                    return new PageRangeResult([], BadPart: raw);
                }

                last = first;
            }
            else if (!int.TryParse(raw[..dash].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out first)
                || !int.TryParse(raw[(dash + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out last)
                || last < first)
            {
                return new PageRangeResult([], BadPart: raw);
            }

            for (var n = first; n <= last; n++)
            {
                if (!byNumber.ContainsKey(n))
                {
                    return new PageRangeResult([], MissingPage: n);
                }

                numbers.Add(n);
            }
        }

        return numbers.Count == 0 ? new PageRangeResult([], BadPart: text ?? string.Empty) : new PageRangeResult([.. numbers.SelectMany(n => byNumber[n])]);
    }
}
