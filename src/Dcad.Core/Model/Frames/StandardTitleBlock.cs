// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// The title block of every shipped plot frame (ISO 7200 fields, 180 x 40 mm; with the history: <see cref="RevisionTitleBlock"/>), as the same data a company's own block is made of
/// (CR-35): a heavy frame, its lines, and for each cell a small caption and a value text. Drawn in a 180 x 40 design space and
/// scaled to the block's size, so the 175 x 35 block of an A4 portrait page keeps its proportions.
/// </summary>
public static class StandardTitleBlock
{
    public const string Id = "dcad/iso7200";

    private const double DesignWidth = 180.0;
    private const double DesignHeight = 40.0;
    private const double Pad = 1.5;
    private const double CaptionMm = 1.8;
    private const double NormalMm = 2.6;
    private const double LargeMm = 3.2;
    private const double TitleMm = 4.5;
    private const double DateMm = 2.4;
    private const double DateWidth = 17.0;
    private const double ValueDrop = 4.1;

    private const int FileDecimals = 4;
    private const int CacheLimit = 32;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(double, double), TitleBlock> Made = new();

    /// <summary>The standard block sized to <paramref name="widthMm"/> x <paramref name="heightMm"/>. A block is immutable, so one is made
    /// per size and shared: a page draws it on every frame.</summary>
    public static TitleBlock Create(double widthMm = DesignWidth, double heightMm = DesignHeight)
    {
        if (Made.Count >= CacheLimit)
        {
            Made.Clear();
        }

        return Made.GetOrAdd((widthMm, heightMm), size => Build(size.Item1, size.Item2));
    }

    private static TitleBlock Build(double widthMm, double heightMm) =>
        new() { Id = Id, Description = "ISO 7200 title block", WidthMm = widthMm, HeightMm = heightMm, Elements = [.. Draw(widthMm, heightMm, left: 0)] };

    /// <summary>A length as a file keeps it, so a block read back equals the one made here and is not taken for an older one.</summary>
    private static double Stored(double mm) => Math.Round(mm, FileDecimals);

    /// <summary>What the block draws, its lower left corner at <paramref name="left"/> on the base line.</summary>
    internal static IReadOnlyList<FrameElement> Draw(double widthMm, double heightMm, double left)
    {
        var sx = widthMm / DesignWidth;
        var sy = heightMm / DesignHeight;
        var elements = new List<FrameElement>
        {
            new RectangleElement { Id = "frame", X = left, Y = 0, Width = widthMm, Height = heightMm, Pen = FramePen.Heavy, Filled = true },
        };

        void Line(double x1, double y1, double x2, double y2, FramePen pen) =>
            elements.Add(new LineElement { Id = $"line-{elements.Count}", X1 = Stored(left + (x1 * sx)), Y1 = Stored(y1 * sy), X2 = Stored(left + (x2 * sx)), Y2 = Stored(y2 * sy), Pen = pen });

        // A cell's lower left corner and size; its caption at the top, its value under it (a tall cell's value stands lower).
        void Cell(double x, double y, double width, double height, string caption, string value, double size, string? date = null)
        {
            var cell = Stored(left + (x * sx) + Pad);
            var top = Stored((y + height) * sy);
            var max = Stored((width * sx) - (2 * Pad));
            var valueTop = Stored(height > 10 ? ((y + (height / 2)) * sy) + (size / 2) - 1 : top - ValueDrop);
            elements.Add(new TextElement { Id = $"caption-{caption}", X = cell, Y = Stored(top - Pad), Text = "{caption." + caption + "}", HeightMm = CaptionMm, MaxWidthMm = max, Role = PenRole.Caption });
            elements.Add(new TextElement { Id = $"value-{caption}", X = cell, Y = valueTop, Text = value, HeightMm = size, MaxWidthMm = date is null ? max : max - DateWidth - Pad });
            if (date is not null)
            {
                elements.Add(new TextElement { Id = $"date-{caption}", X = Stored(cell + max), Y = valueTop, Anchor = TextAnchor.TopRight, Text = date, HeightMm = DateMm, MaxWidthMm = DateWidth });
            }
        }

        Line(62, 0, 62, 40, FramePen.Medium);
        Line(135, 0, 135, 40, FramePen.Medium);
        Line(0, 30, 62, 30, FramePen.Thin);
        Line(0, 20, 62, 20, FramePen.Thin);
        Line(0, 10, 62, 10, FramePen.Medium);
        Line(31, 0, 31, 10, FramePen.Thin);
        Line(62, 30, 135, 30, FramePen.Medium);
        Line(62, 10, 135, 10, FramePen.Medium);
        Line(135, 30, 180, 30, FramePen.Medium);
        Line(135, 20, 180, 20, FramePen.Medium);
        Line(153, 0, 153, 20, FramePen.Thin);

        // CR-46: every field ISO 7200 asks for; a value nobody gave prints nothing, never a made-up word or today's date.
        Cell(0, 30, 62, 10, "DrawnBy", "{CreatedBy}", NormalMm, "{CreatedDate}");
        Cell(0, 20, 62, 10, "CheckedBy", "{CheckedBy}", NormalMm, "{CheckedDate}");
        Cell(0, 10, 62, 10, "ApprovedBy", "{ApprovedBy}", NormalMm, "{ApprovedDate}");
        Cell(0, 0, 31, 10, "DocumentType", "{Sheet.Type}", NormalMm);
        Cell(31, 0, 31, 10, "DateOfIssue", "{DateOfIssue}", NormalMm);
        Cell(62, 30, 73, 10, "Project", "{ProjectName}", LargeMm);
        Cell(62, 10, 73, 20, "Title", "{Sheet.Title}", TitleMm);
        Cell(62, 0, 73, 10, "Customer", "{Customer}", NormalMm);
        Cell(135, 30, 45, 10, "LegalOwner", "{LegalOwner}", LargeMm);
        Cell(135, 20, 45, 10, "DocumentNumber", "{DocumentNumber}", LargeMm);
        Cell(135, 0, 18, 20, "Revision", "{Revision}", TitleMm);
        Cell(153, 0, 27, 20, "Sheet", "{page}", LargeMm);

        return elements;
    }
}
