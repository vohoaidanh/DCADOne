// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A column of a <see cref="TableBlock"/>: a header and, for each row, a value expression over the row's fields
/// (<c>{row.description}</c>) and the usual variables.</summary>
public sealed record TableColumn
{
    public required double WidthMm { get; init; }

    /// <summary>A translated fixed text (a name in the print language's captions), or empty.</summary>
    public string HeaderKey { get; init; } = string.Empty;

    /// <summary>A literal header, used when <see cref="HeaderKey"/> is empty.</summary>
    public string Header { get; init; } = string.Empty;

    public required string Value { get; init; }

    public BlockTextAlign Align { get; init; }
}

/// <summary>
/// CR-34: a block that repeats a row for each item of a project list - the revision history (Rev, Date, Author, what
/// changed), the list of pages. The list is named by <see cref="Source"/> (an id the renderer knows); the columns say what each
/// row shows. The table has a fixed number of rows, as a printed form has: it shows the latest <see cref="Rows"/> items.
/// </summary>
public sealed record TableBlock : PageBlock
{
    public const string RevisionsSource = "revisions";
    public const string SheetsSource = "sheets";

    /// <summary>The most rows a table may have; a form has a handful, and a file that says billions would hang every repaint.</summary>
    public const int MaxRows = 200;

    public required string Source { get; init; }

    public ValueList<TableColumn> Columns { get; init; } = [];

    public int Rows { get; init; } = 5;

    public double RowHeightMm { get; init; } = 6.0;

    public double HeaderHeightMm { get; init; } = 6.0;

    /// <summary>Newest item in the first row; otherwise the oldest of those shown is first.</summary>
    public bool NewestFirst { get; init; }

    /// <summary>The rows fill from the bottom of the table up (the empty ones are above), as a revision table beside the
    /// title block is read.</summary>
    public bool FillFromBottom { get; init; }

    public override double WidthMm => Columns.Sum(c => c.WidthMm);

    public override double HeightMm => HeaderHeightMm + (Rows * RowHeightMm);
}
