// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;
using Dcad.Core.Validation;

namespace Dcad.Core.Model;

/// <summary>
/// CR-34: checks a page template - the ids, the paper and its frame, and every block - so one that cannot be drawn is
/// refused when it is saved or loaded, with a message that says which part is wrong. Pure; knows no renderer.
/// </summary>
public static partial class TemplateValidator
{
    /// <summary>A library template's id: <c>namespace/name</c>, lower case (the file is <c>templates/&lt;namespace&gt;/&lt;name&gt;.json</c>).</summary>
    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]*/[a-z0-9][a-z0-9._-]*$")]
    private static partial Regex LibraryIdPattern();

    public static bool IsLibraryId(string? id) => id is not null && LibraryIdPattern().IsMatch(id);

    /// <param name="template">The template to check.</param>
    /// <param name="forLibrary">It is to be stored in a library, so its id must be a library id.</param>
    public static IReadOnlyList<ValidationError> Validate(SheetTemplate template, bool forLibrary = false)
    {
        ArgumentNullException.ThrowIfNull(template);
        var subject = $"template:{template.Id}";
        var errors = new List<ValidationError>();

        void Add(string code, string message) => errors.Add(new ValidationError(code, message, subject));

        if (string.IsNullOrWhiteSpace(template.Id))
        {
            Add("TEMPLATE_ID_EMPTY", "A template needs an id.");
        }
        else if (forLibrary && !IsLibraryId(template.Id))
        {
            Add("TEMPLATE_ID_INVALID", $"'{template.Id}' is not a library template id (lower case, namespace/name, e.g. 'acme/a3-revisions').");
        }

        if (string.IsNullOrWhiteSpace(template.Paper))
        {
            Add("TEMPLATE_PAPER_EMPTY", "A template needs a paper name.");
        }

        if (template.WidthMm <= 0 || template.HeightMm <= 0)
        {
            Add("TEMPLATE_SIZE_INVALID", "The paper must have a width and a height.");
        }

        if (template.ZoneColumns < 1 || template.ZoneRows < 1)
        {
            Add("TEMPLATE_ZONES_INVALID", "The zone grid needs at least one column and one row.");
        }

        if (new[] { template.MarginLeftMm, template.MarginTopMm, template.MarginRightMm, template.MarginBottomMm, template.ZoneStripWidthMm }.Any(m => m < 0))
        {
            Add("TEMPLATE_MARGIN_INVALID", "Margins and the zone strip cannot be negative.");
        }
        else if (template.WidthMm > 0 && template.HeightMm > 0 && (template.DrawingWidthMm <= 0 || template.DrawingHeightMm <= 0))
        {
            Add("TEMPLATE_FRAME_INVALID", "The margins leave no room to draw on.");
        }

        foreach (var language in template.Names.Keys.Where(k => k.Length != 2 || k.Any(c => c is < 'a' or > 'z')))
        {
            Add("TEMPLATE_NAME_LANGUAGE_INVALID", $"'{language}' is not a language code (two lower-case letters, e.g. 'en').");
        }

        foreach (var group in template.Blocks.GroupBy(b => b.Id, StringComparer.Ordinal).Where(g => g.Key.Length == 0 || g.Count() > 1))
        {
            Add("TEMPLATE_BLOCK_ID_INVALID", group.Key.Length == 0 ? "A block needs an id." : $"Block '{group.Key}' is declared more than once.");
        }

        foreach (var block in template.Blocks)
        {
            CheckBlock(template, block, Add);
        }

        return errors;
    }

    private static void CheckBlock(SheetTemplate template, PageBlock block, Action<string, string> add)
    {
        var name = $"Block '{block.Id}'";
        if (block.WidthMm <= 0 || block.HeightMm <= 0)
        {
            add("TEMPLATE_BLOCK_SIZE_INVALID", $"{name} has no size.");
            return;
        }

        if (block.OffsetXMm < 0 || block.OffsetYMm < 0
            || block.OffsetXMm + block.WidthMm > template.DrawingWidthMm + 1e-6 || block.OffsetYMm + block.HeightMm > template.DrawingHeightMm + 1e-6)
        {
            add("TEMPLATE_BLOCK_TOO_BIG", $"{name} does not fit inside the drawing area.");
        }

        switch (block)
        {
            case CellBlock cells:
                foreach (var cell in cells.Cells.Where(c => c.Width <= 0 || c.Height <= 0 || c.X < -1e-6 || c.Y < -1e-6 || c.X + c.Width > cells.Width + 1e-6 || c.Y + c.Height > cells.Height + 1e-6))
                {
                    add("TEMPLATE_CELL_OUTSIDE", $"{name} has a cell ({cell.X:0.#}, {cell.Y:0.#}) outside the block.");
                }

                break;
            case TableBlock table:
                if (table.Columns.Count == 0)
                {
                    add("TEMPLATE_TABLE_COLUMNS", $"{name} has no columns.");
                }

                if (table.Rows is < 1 or > TableBlock.MaxRows || table.RowHeightMm <= 0 || table.HeaderHeightMm < 0)
                {
                    add("TEMPLATE_TABLE_ROWS", $"{name} needs at least one row of a height.");
                }

                if (table.Columns.Any(c => c.WidthMm <= 0))
                {
                    add("TEMPLATE_TABLE_COLUMN_WIDTH", $"{name} has a column with no width.");
                }

                break;
        }
    }
}
