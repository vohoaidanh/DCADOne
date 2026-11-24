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

    private const double Reach = 5000.0;

    /// <summary>A library frame's id: <c>namespace/name</c>, lower case (the file is <c>plotframes/&lt;namespace&gt;/&lt;name&gt;.json</c>).</summary>
    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]*/[a-z0-9][a-z0-9._-]*$")]
    private static partial Regex LibraryIdPattern();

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

        if (format.Grid.Columns < 1 || format.Grid.Rows < 1 || format.Grid.Columns > 100 || format.Grid.Rows > 100)
        {
            add("FRAME_GRID_INVALID", "The reference grid needs at least one column and one row (at most 100).");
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

    private static void CheckPlacement(PlotFrame frame, TitleBlockPlacement placement, Action<string, string> add)
    {
        var block = placement.Block;
        var name = $"Title block '{block.Id}'";
        if (string.IsNullOrWhiteSpace(block.Id))
        {
            add("FRAME_BLOCK_ID_INVALID", "A title block needs an id.");
        }

        if (!(block.WidthMm > 0) || !(block.HeightMm > 0))
        {
            add("FRAME_BLOCK_SIZE_INVALID", $"{name} has no size.");
            return;
        }

        var format = frame.Format;
        if (placement.OffsetXMm < 0 || placement.OffsetYMm < 0
            || placement.OffsetXMm + block.WidthMm > format.DrawingWidthMm + 1e-6 || placement.OffsetYMm + block.HeightMm > format.DrawingHeightMm + 1e-6)
        {
            add("FRAME_BLOCK_TOO_BIG", $"{name} does not fit inside the drawing area.");
        }

        CheckElements(name, block.Elements, block.WidthMm, block.HeightMm, add);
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
            foreach (var (x, y) in Points(element))
            {
                if (double.IsNaN(x) || double.IsNaN(y) || x < -1e-6 || y < -1e-6 || x > width + 1e-6 || y > height + 1e-6)
                {
                    add("FRAME_ELEMENT_OUTSIDE", $"{owner} has element '{element.Id}' outside it.");
                    break;
                }
            }

            var pen = element switch { LineElement line => line.Pen, RectangleElement rectangle => rectangle.Pen, _ => null };
            if (pen is not null && (!(pen.WidthMm > 0) || pen.WidthMm > 10))
            {
                add("FRAME_ELEMENT_STYLE", $"{owner}: element '{element.Id}' needs a line width between 0 and 10 mm.");
            }

            if (element is TextElement text && (!(text.HeightMm >= 0.2) || text.HeightMm > 200 || text.MaxWidthMm < 0 || double.IsNaN(text.RotationDeg)))
            {
                add("FRAME_ELEMENT_STYLE", $"{owner}: text '{element.Id}' needs letters from 0.2 to 200 mm high and no negative width.");
            }
        }
    }

    /// <summary>The corners an element touches, which must lie inside what holds it.</summary>
    private static IEnumerable<(double X, double Y)> Points(FrameElement element)
    {
        switch (element)
        {
            case LineElement line:
                yield return (line.X1, line.Y1);
                yield return (line.X2, line.Y2);
                break;
            case RectangleElement rectangle:
                yield return (rectangle.X, rectangle.Y);
                yield return (rectangle.X + rectangle.Width, rectangle.Y + rectangle.Height);
                break;
            case TextElement text:
                yield return (text.X, text.Y);
                break;
        }
    }
}
