// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>
/// CR-34: what the expressions of a template block mean for one page - the project, the page, the print language's captions.
/// One place decides how a cell's text is made, so the screen, a PDF and a preview in the template editor read the same.
/// <para>
/// An expression is text with <c>{variables}</c> (<see cref="VariableResolver"/>: <c>{Project.Name}</c>, <c>{Sheet.Number}</c>, ...)
/// and the block's own: <c>{page}</c> ("Page 2 / 7"), <c>{caption.Revision}</c> (a translated fixed text), <c>{row.description}</c> (a
/// field of the table row being drawn). <c>{a|b|c}</c> is the first of them that has a value, so a title block says "what the page
/// was given, else what the project has".
/// </para>
/// </summary>
public sealed class BlockContent(ProjectDocument? document, Sheet sheet, TitleBlockCaptions captions, DateTimeOffset? now = null)
{
    private const string UnknownMark = "?{";

    public ProjectDocument? Document { get; } = document;

    public Sheet Sheet { get; } = sheet ?? throw new ArgumentNullException(nameof(sheet));

    public TitleBlockCaptions Captions { get; } = captions ?? throw new ArgumentNullException(nameof(captions));

    /// <summary>The text of <paramref name="expression"/>; <paramref name="row"/> is the table row it is drawn for, if any.</summary>
    public string Evaluate(string? expression, IReadOnlyDictionary<string, string>? row = null) =>
        VariableResolver.Resolve(expression, Document, Sheet, now, name => Lookup(name, row));

    /// <summary>The value of a cell: its expression, else its fallback when that comes out empty or unknown.</summary>
    public string ValueOf(BlockCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var value = Evaluate(cell.Value);
        return string.IsNullOrEmpty(value) || value.StartsWith(UnknownMark, StringComparison.Ordinal) ? Evaluate(cell.Fallback) : value;
    }

    /// <summary>The caption of a cell: its translated fixed text, else its own literal.</summary>
    public string CaptionOf(BlockCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        return string.IsNullOrEmpty(cell.CaptionKey) ? cell.Caption : Captions.Text(cell.CaptionKey);
    }

    /// <summary>The header of a table column, the same way.</summary>
    public string HeaderOf(TableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return string.IsNullOrEmpty(column.HeaderKey) ? column.Header : Captions.Text(column.HeaderKey);
    }

    private string? Lookup(string name, IReadOnlyDictionary<string, string>? row)
    {
        if (!name.Contains('|', StringComparison.Ordinal))
        {
            return Own(name, row);
        }

        foreach (var alternative in name.Split('|', StringSplitOptions.TrimEntries))
        {
            var value = Own(alternative, row) ?? Standard(alternative);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }

    /// <summary>The variables of a block; null for any other (the standard resolver's).</summary>
    private string? Own(string name, IReadOnlyDictionary<string, string>? row)
    {
        if (name.Equals("page", StringComparison.OrdinalIgnoreCase))
        {
            return Captions.Page(Sheet.Number, Document?.Sheets.Count ?? 1);
        }

        if (name.StartsWith("caption.", StringComparison.OrdinalIgnoreCase))
        {
            return Captions.Text(name["caption.".Length..]);
        }

        if (name.StartsWith("row.", StringComparison.OrdinalIgnoreCase))
        {
            return row is not null && row.TryGetValue(name["row.".Length..], out var field) ? field : string.Empty;
        }

        return null;
    }

    private string Standard(string name)
    {
        var value = VariableResolver.Resolve("{" + name + "}", Document, Sheet, now);
        return value.StartsWith(UnknownMark, StringComparison.Ordinal) ? string.Empty : value;
    }
}
