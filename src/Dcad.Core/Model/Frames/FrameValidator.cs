// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;
using Dcad.Core.Validation;

namespace Dcad.Core.Model;

/// <summary>
/// CR-34 / CR-35: checks a plot frame - the id, the page format, every title block and element - so one that cannot be drawn is
/// refused when it is saved or loaded, with a message that says which part is wrong. Pure; knows no renderer.
/// </summary>
public static partial class FrameValidator
{
    /// <summary>The most elements one title block or one plot frame may hold (a drawing, not a database).</summary>
    public const int MaxElements = 2000;

    /// <summary>The most title blocks one plot frame may place.</summary>
    public const int MaxTitleBlocks = 8;

    /// <summary>The most columns of a reference grid (numbers) and rows (letters A to Z).</summary>
    public const int MaxColumns = 100;

    public const int MaxRows = 26;

    private const double Reach = 5000.0;

    /// <summary>A library frame's id: <c>namespace/name</c>, lower case (the file is <c>plotframes/&lt;namespace&gt;/&lt;name&gt;.json</c>).</summary>
    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]*/[a-z0-9][a-z0-9._-]*$")]
    private static partial Regex LibraryIdPattern();

    /// <summary>An own field's key: it stands in an expression, so no braces, bars, quotes or spaces.</summary>
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_.-]{0,63}$")]
    private static partial Regex FieldKeyPattern();

    /// <summary>CR-46: whether a title block may define a field with this key (well formed, and not one dcad has).</summary>
    public static bool IsOwnFieldKey(string? key) => key is not null && FieldKeyPattern().IsMatch(key) && FrameFields.Find(key) is null;

    public static bool IsLibraryId(string? id) => id is not null && LibraryIdPattern().IsMatch(id);

    /// <param name="frame">The frame to check.</param>
    /// <param name="forLibrary">It is to be stored in a library, so its id must be a library id.</param>
    public static IReadOnlyList<ValidationError> Validate(PlotFrame frame, bool forLibrary = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var subject = $"frame:{frame.Id}";
        var errors = new List<ValidationError>();

        void Add(string code, string message) => errors.Add(new ValidationError(code, message, subject));

        if (string.IsNullOrWhiteSpace(frame.Id))
        {
            Add("FRAME_ID_EMPTY", "A frame needs an id.");
        }
        else if (forLibrary && !IsLibraryId(frame.Id))
        {
            Add("FRAME_ID_INVALID", $"'{frame.Id}' is not a library frame id (lower case, namespace/name, e.g. 'acme/a3-revisions').");
        }

        foreach (var language in frame.Names.Keys.Where(k => k.Length != 2 || k.Any(c => c is < 'a' or > 'z')))
        {
            Add("FRAME_NAME_LANGUAGE_INVALID", $"'{language}' is not a language code (two lower-case letters, e.g. 'en').");
        }

        CheckFormat(frame.Format, Add);

        if (frame.TitleBlocks.Count > MaxTitleBlocks)
        {
            Add("FRAME_ELEMENT_LIMIT", $"A frame may place at most {MaxTitleBlocks} title blocks.");
        }

        foreach (var placement in frame.TitleBlocks.Take(MaxTitleBlocks))
        {
            CheckPlacement(frame, placement, Add);
        }

        CheckElements("The frame", frame.Elements, frame.Format.WidthMm, frame.Format.HeightMm, Add);
        return errors;
    }

    /// <summary>
    /// What protects the renderer when a project is read: the limits, ids, sizes and styles of <see cref="Validate"/>, not the
    /// geometry a company may bend on purpose (a block that sticks out, an element beyond its block).
    /// </summary>
    public static IReadOnlyList<ValidationError> ValidateForLoad(PlotFrame frame) =>
        [.. Validate(frame).Where(e => e.Code is not ("FRAME_BLOCK_TOO_BIG" or "FRAME_ELEMENT_OUTSIDE" or "FRAME_FORMAT_INVALID"))];

    private static void CheckFormat(PageFormat format, Action<string, string> add)
    {
        if (string.IsNullOrWhiteSpace(format.Paper))
        {
            add("FRAME_PAPER_EMPTY", "A frame needs a paper name.");
        }

        if (!(format.WidthMm > 0) || !(format.HeightMm > 0) || format.WidthMm > Reach || format.HeightMm > Reach)
        {
            add("FRAME_SIZE_INVALID", "The paper must have a width and a height.");
        }

        if (format.Grid.Columns < 1 || format.Grid.Rows < 1 || format.Grid.Columns > MaxColumns || format.Grid.Rows > MaxRows)
        {
            add("FRAME_GRID_INVALID", $"The reference grid needs at least one column and one row (at most {MaxColumns} columns and {MaxRows} rows, a row being a letter).");
        }

        if (new[] { format.MarginLeftMm, format.MarginTopMm, format.MarginRightMm, format.MarginBottomMm, format.Grid.StripWidthMm }.Any(m => m < 0 || double.IsNaN(m)))
        {
            add("FRAME_MARGIN_INVALID", "Margins and the label strip cannot be negative.");
        }
        else if (format.WidthMm > 0 && format.HeightMm > 0 && (format.DrawingWidthMm <= 0 || format.DrawingHeightMm <= 0))
        {
            add("FRAME_FORMAT_INVALID", "The margins leave no room to draw on.");
        }
    }

    /// <summary>CR-35 step 7: a title block on its own - a library item, or one being edited.</summary>
    /// <param name="block">The block to check.</param>
    /// <param name="forLibrary">It is to be stored in a library, so its id must be a library id.</param>
    public static IReadOnlyList<ValidationError> Validate(TitleBlock block, bool forLibrary = false)
    {
        ArgumentNullException.ThrowIfNull(block);
        var subject = $"titleblock:{block.Id}";
        var errors = new List<ValidationError>();
        CheckBlock(block, forLibrary, (code, message) => errors.Add(new ValidationError(code, message, subject)));
        return errors;
    }

    /// <summary>The id, the size and the elements of a block; false when it has no size (nothing else can be checked).</summary>
    private static bool CheckBlock(TitleBlock block, bool forLibrary, Action<string, string> add)
    {
        var name = $"Title block '{block.Id}'";
        if (string.IsNullOrWhiteSpace(block.Id))
        {
            add("FRAME_BLOCK_ID_INVALID", "A title block needs an id.");
        }
        else if (forLibrary && !IsLibraryId(block.Id))
        {
            add("FRAME_BLOCK_ID_INVALID", $"'{block.Id}' is not a library title block id (lower case, namespace/name, e.g. 'acme/title-a').");
        }

        if (!(block.WidthMm > 0) || !(block.HeightMm > 0) || block.WidthMm > Reach || block.HeightMm > Reach)
        {
            add("FRAME_BLOCK_SIZE_INVALID", $"{name} has no size.");
            return false;
        }

        CheckElements(name, block.Elements, block.WidthMm, block.HeightMm, add);
        foreach (var field in block.OwnFields.Where(f => !IsOwnFieldKey(f.Key) || f.IsStandard || f.Owner is FieldOwner.Automatic))
        {
            add("FRAME_FIELD_INVALID", $"{name}: '{field.Key}' cannot be a field of its own (letters, digits, '_', '-' and '.', and no name dcad uses).");
        }

        foreach (var key in block.OwnFields.GroupBy(f => f.Key, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key))
        {
            add("FRAME_FIELD_INVALID", $"{name} defines the field '{key}' twice.");
        }

        return true;
    }

    private static void CheckPlacement(PlotFrame frame, TitleBlockPlacement placement, Action<string, string> add)
    {
        var block = placement.Block;
        var name = $"Title block '{block.Id}'";
        if (!CheckBlock(block, forLibrary: false, add))
        {
            return;
        }

        var format = frame.Format;
        if (placement.OffsetXMm < 0 || placement.OffsetYMm < 0
            || placement.OffsetXMm + block.WidthMm > format.DrawingWidthMm + 1e-6 || placement.OffsetYMm + block.HeightMm > format.DrawingHeightMm + 1e-6)
        {
            add("FRAME_BLOCK_TOO_BIG", $"{name} does not fit inside the drawing area.");
        }
    }

    private static void CheckElements(string owner, Collections.ValueList<FrameElement> elements, double width, double height, Action<string, string> add)
    {
        if (elements.Count > MaxElements)
        {
            add("FRAME_ELEMENT_LIMIT", $"{owner} holds more than {MaxElements} elements.");
            return;
        }

        foreach (var group in elements.GroupBy(e => e.Id, StringComparer.Ordinal).Where(g => g.Key.Length == 0 || g.Count() > 1))
        {
            add("FRAME_ELEMENT_ID_INVALID", group.Key.Length == 0 ? $"{owner} has an element with no id." : $"{owner} declares element '{group.Key}' more than once.");
        }

        foreach (var element in elements)
        {
            foreach (var (x, y) in element.Corners)
            {
                if (double.IsNaN(x) || double.IsNaN(y) || x < -1e-6 || y < -1e-6 || x > width + 1e-6 || y > height + 1e-6)
                {
                    add("FRAME_ELEMENT_OUTSIDE", $"{owner} has element '{element.Id}' outside it.");
                    break;
                }
            }

            if (element.StyleProblem is { } problem)
            {
                add("FRAME_ELEMENT_STYLE", $"{owner}: element '{element.Id}' {problem}.");
            }
        }
    }
}
