// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Engine.Reports;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.Parts.Table;

/// <summary>What one line of an imported file does to the library.</summary>
public enum PartImportKind
{
    New,
    Changed,
    Same,
    Error,
}

/// <summary>One line of an import, as the preview lists it: the part before (null for a new one) and after, or why the line
/// is left out.</summary>
public sealed record PartImportRow(int Line, string Label, PartImportKind Kind, Part? Before, Part? After, string? Error);

/// <summary>What an import would do; nothing is saved until the preview is accepted. <see cref="Error"/> = the file as a
/// whole cannot be read.</summary>
public sealed record PartImport(IReadOnlyList<PartImportRow> Rows, string? Error)
{
    /// <summary>The parts to save: the new and the changed ones.</summary>
    public IReadOnlyList<Part> ToSave => [.. Rows.Where(r => r.Kind is PartImportKind.New or PartImportKind.Changed).Select(r => r.After!)];
}

/// <summary>
/// P9 Import / Export: a table of parts whose header row is the columns' keys (<c>id</c>, <c>group</c>, <c>maker</c>, …, then
/// the field keys), so a file exported here comes back unchanged. Export goes through the report renderers (CSV built in,
/// xlsx from the Excel plugin); import reads CSV - comma, semicolon or tab, as the header row shows.
/// </summary>
public static class PartCsv
{
    public const string TableId = "parts";

    /// <summary>The parts as a report table (every cell text, in the columns' order).</summary>
    public static ReportTable Table(IReadOnlyList<Part> parts, IReadOnlyList<PartColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(columns);
        return new ReportTable(
            TableId,
            [.. columns.Select(c => new ReportColumn(c.Key, ReportValueKind.Text))],
            [.. parts.Select(p => (IReadOnlyList<object?>)[.. columns.Select(c => (object?)c.Read(p))])]);
    }

    /// <summary>
    /// What importing <paramref name="text"/> would do. A line names its part by <c>id</c>, else by maker and part number; a
    /// part the library lacks is made in its <c>group</c> with the group's starting functions. A cell writes its column (an
    /// empty field cell takes the value away; an empty maker, part number or group is left as it is); a column the file lacks
    /// is not touched. A line with a value its column does not take is left out with the reason.
    /// </summary>
    public static PartImport Read(string text, IPartCatalog catalog, IReadOnlyList<AttributeDef> definitions, Func<PartId, Part?> existing)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(existing);
        var lines = Parse(text);
        if (lines.Count == 0 || lines[0].All(h => h.Trim().Length == 0))
        {
            return new PartImport([], LibraryStrings.PartsImportNoHeader);
        }

        var header = lines[0].Select(h => h.Trim()).ToList();
        var own = PartColumns.Own(catalog).ToDictionary(c => c.Key, StringComparer.Ordinal);
        var columns = header.Select(key => own.TryGetValue(key, out var column) ? column : key.Length == 0 ? null : PartColumns.Field(catalog, definitions, key)).ToList();
        int At(string key) => header.IndexOf(key);
        var rows = new List<PartImportRow>();
        var seen = new HashSet<PartId>();
        for (var i = 1; i < lines.Count; i++)
        {
            var cells = lines[i];
            if (cells.All(c => c.Trim().Length == 0))
            {
                continue;
            }

            string Cell(string key) => At(key) is var at and >= 0 && at < cells.Count ? cells[at].Trim() : string.Empty;
            var line = i + 1;
            var (maker, number) = (Cell(PartColumns.Maker), Cell(PartColumns.PartNumber));
            PartId? id = PartId.TryParse(Cell(PartColumns.Id), out var typed) ? typed : PartStarts.IdFor(maker, number);
            if (id is not { } partId)
            {
                rows.Add(new(line, string.Join(" ", maker, number).Trim(), PartImportKind.Error, null, null, LibraryStrings.PartsImportNoId));
                continue;
            }

            if (!seen.Add(partId))
            {
                rows.Add(new(line, partId.Value, PartImportKind.Error, null, null, LibraryStrings.PartsImportTwice));
                continue;
            }

            var before = existing(partId);
            Part part;
            if (before is not null)
            {
                part = before;
            }
            else if (ProductGroupId.TryParse(Cell(PartColumns.Group), out var group) && PartCategories.Of(catalog).Contains(group))
            {
                part = ProductGroups.NewPart(catalog, group, partId, maker.Length > 0 ? maker : partId.Value.Split('/')[0], number.Length > 0 ? number : partId.Value.Split('/')[^1]);
            }
            else
            {
                rows.Add(new(line, partId.Value, PartImportKind.Error, null, null, LibraryStrings.PartsImportNoGroup));
                continue;
            }

            string? error = null;
            for (var c = 0; c < columns.Count && c < cells.Count && error is null; c++)
            {
                var column = columns[c];
                var value = cells[c].Trim();
                if (column is null || column.IsReadOnly || (!column.IsField && value.Length == 0) || column.Read(part) == value)
                {
                    continue;
                }

                var written = column.Write(part, value);
                (part, error) = written.Part is { } changed ? (changed, null) : (part, written.Error);
            }

            rows.Add(error is not null
                ? new(line, partId.Value, PartImportKind.Error, before, null, error)
                : new(line, partId.Value, before is null ? PartImportKind.New : Equals(before, part) ? PartImportKind.Same : PartImportKind.Changed, before, part, null));
        }

        return new PartImport(rows, null);
    }

    /// <summary>RFC 4180 cells: quoted cells may hold the separator, quotes (doubled) and line breaks; the separator is tab,
    /// else semicolon when the header row has one and no comma, else comma.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.TrimStart('﻿');
        var firstLine = text.Split('\n')[0];
        var separator = firstLine.Contains('\t', StringComparison.Ordinal) ? '\t'
            : firstLine.Contains(';', StringComparison.Ordinal) && !firstLine.Contains(',', StringComparison.Ordinal) ? ';'
            : ',';
        var lines = new List<IReadOnlyList<string>>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"' && cell.Length == 0)
            {
                quoted = true;
            }
            else if (c == separator)
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else if (c is '\n' or '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                cells.Add(cell.ToString());
                cell.Clear();
                lines.Add(cells);
                cells = [];
            }
            else
            {
                cell.Append(c);
            }
        }

        if (cell.Length > 0 || cells.Count > 0)
        {
            cells.Add(cell.ToString());
            lines.Add(cells);
        }

        return lines;
    }
}
