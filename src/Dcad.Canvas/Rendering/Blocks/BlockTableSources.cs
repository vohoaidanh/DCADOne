// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>
/// CR-34: a list of the project a <see cref="TableBlock"/> repeats a row for. A source names its fields; a column's
/// expression reads them as <c>{row.field}</c>. A new list (the cable list, a parts list) is a new source added to
/// <see cref="BlockTableSources.All"/> - the block, the painter and the file format do not change.
/// </summary>
public interface IBlockTableSource
{
    /// <summary>The id a <see cref="TableBlock.Source"/> names.</summary>
    string Id { get; }

    /// <summary>The fields of a row, for a template editor's list.</summary>
    IReadOnlyList<string> Fields { get; }

    /// <summary>The rows, in the order of the list (oldest first).</summary>
    IReadOnlyList<IReadOnlyDictionary<string, string>> Rows(ProjectDocument? document, Sheet sheet);
}

/// <summary>The lists a table block can show.</summary>
public static class BlockTableSources
{
    public static IReadOnlyList<IBlockTableSource> All { get; } = [new RevisionsSource(), new SheetsSource()];

    public static IBlockTableSource? Find(string id) => All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    private static Dictionary<string, string> Row(params (string Key, string Value)[] fields) =>
        fields.ToDictionary(f => f.Key, f => f.Value, StringComparer.OrdinalIgnoreCase);

    /// <summary>The project's revisions: the history of what changed.</summary>
    private sealed class RevisionsSource : IBlockTableSource
    {
        public string Id => TableBlock.RevisionsSource;

        public IReadOnlyList<string> Fields { get; } = ["index", "rev", "date", "author", "description"];

        public IReadOnlyList<IReadOnlyDictionary<string, string>> Rows(ProjectDocument? document, Sheet sheet) =>
            [.. (document?.Revisions ?? []).Select((r, i) => Row(
                ("index", (i + 1).ToString(CultureInfo.InvariantCulture)),
                ("rev", r.Rev),
                ("date", r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                ("author", r.Author),
                ("description", r.Description)))];
    }

    /// <summary>The pages in order: a contents list.</summary>
    private sealed class SheetsSource : IBlockTableSource
    {
        public string Id => TableBlock.SheetsSource;

        public IReadOnlyList<string> Fields { get; } = ["number", "title"];

        public IReadOnlyList<IReadOnlyDictionary<string, string>> Rows(ProjectDocument? document, Sheet sheet) =>
            [.. (document?.Sheets.Values ?? []).OrderBy(s => s.Number).Select(s => Row(
                ("number", s.Number.ToString(CultureInfo.InvariantCulture)),
                ("title", s.Title)))];
    }
}
