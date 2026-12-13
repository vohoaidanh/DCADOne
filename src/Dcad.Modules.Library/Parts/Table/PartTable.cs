// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Modules.Library.Parts.Table;

/// <summary>What a table edit gives: the parts it changed (in row order), or the first error - then nothing changes.</summary>
public sealed record PartTableResult(IReadOnlyList<Part> Changed, string? Error)
{
    public bool Succeeded => Error is null;
}

/// <summary>
/// P9 (EPLAN parts management, "many rows at once"): the table edits over the parts shown - one cell, a paste of a block of
/// cells (tab-separated, as a spreadsheet copies), fill down, find / replace in a column. Every edit is all or nothing: one
/// value that a column does not take changes no part.
/// </summary>
public static class PartTable
{
    public static PartTableResult Set(IReadOnlyList<Part> rows, int row, PartColumn column, string text)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(text);
        return Edit(rows, [(row, column, text)]);
    }

    /// <summary>The cells of <paramref name="text"/> from (<paramref name="row"/>, <paramref name="column"/>) on; cells past
    /// the last row or column are left out. One cell pasted on several selected rows fills each of them.</summary>
    public static PartTableResult Paste(IReadOnlyList<Part> rows, IReadOnlyList<PartColumn> columns, int row, int column, string text, IReadOnlyList<int>? selected = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (lines.Count > 1 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        var cells = new List<(int Row, PartColumn Column, string Text)>();
        if (lines.Count == 1 && !lines[0].Contains('\t', StringComparison.Ordinal) && selected is { Count: > 1 } && column >= 0 && column < columns.Count)
        {
            cells.AddRange(selected.Select(r => (r, columns[column], lines[0])));
            return Edit(rows, cells);
        }

        for (var i = 0; i < lines.Count && row + i < rows.Count; i++)
        {
            var values = lines[i].Split('\t');
            for (var j = 0; j < values.Length && column + j < columns.Count; j++)
            {
                if (!columns[column + j].IsReadOnly)
                {
                    cells.Add((row + i, columns[column + j], values[j]));
                }
            }
        }

        return Edit(rows, cells);
    }

    /// <summary>The first selected row's value of <paramref name="column"/> into every other selected row.</summary>
    public static PartTableResult FillDown(IReadOnlyList<Part> rows, IReadOnlyList<int> selected, PartColumn column)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(column);
        var ordered = selected.Where(r => r >= 0 && r < rows.Count).Distinct().Order().ToList();
        if (ordered.Count < 2)
        {
            return new PartTableResult([], null);
        }

        var value = column.Read(rows[ordered[0]]);
        return Edit(rows, [.. ordered.Skip(1).Select(r => (r, column, value))]);
    }

    /// <summary><paramref name="find"/> (any case) replaced by <paramref name="replacement"/> in the column's text of the
    /// selected rows, or of every row when none is selected.</summary>
    public static PartTableResult Replace(IReadOnlyList<Part> rows, IReadOnlyList<int> selected, PartColumn column, string find, string replacement)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(replacement);
        if (find.Length == 0)
        {
            return new PartTableResult([], null);
        }

        var scope = selected.Count > 0 ? selected.Where(r => r >= 0 && r < rows.Count).Distinct().Order() : Enumerable.Range(0, rows.Count);
        var cells = new List<(int, PartColumn, string)>();
        foreach (var r in scope)
        {
            var text = column.Read(rows[r]);
            if (text.Contains(find, StringComparison.OrdinalIgnoreCase))
            {
                cells.Add((r, column, text.Replace(find, replacement, StringComparison.OrdinalIgnoreCase)));
            }
        }

        return Edit(rows, cells);
    }

    private static PartTableResult Edit(IReadOnlyList<Part> rows, IReadOnlyList<(int Row, PartColumn Column, string Text)> cells)
    {
        var parts = rows.ToArray();
        foreach (var (row, column, text) in cells)
        {
            if (row < 0 || row >= parts.Length || column.Read(parts[row]) == text)
            {
                continue;
            }

            var written = column.Write(parts[row], text);
            if (written.Part is not { } part)
            {
                return new PartTableResult([], written.Error);
            }

            parts[row] = part;
        }

        return new PartTableResult([.. parts.Where((p, i) => !Equals(p, rows[i]))], null);
    }
}
