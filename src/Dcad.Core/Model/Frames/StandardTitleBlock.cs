// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// The title block every shipped plot frame has (ISO 7200 fields, 180 x 40 mm), as the same data a company's own block is made of
/// (CR-35): a heavy frame, its lines, and for each cell a small caption and a value text. Drawn in a 180 x 40 design space and
/// scaled to the block's size, so the 175 x 35 block of an A4 portrait page keeps its proportions.
/// </summary>
public static class StandardTitleBlock
{
    public const string Id = "dcad/iso7200";

    private const double DesignWidth = 180.0;
    private const double DesignHeight = 40.0;
    private const double Pad = 1.5;
    private const double CaptionMm = 1.6;
    private const double NormalMm = 2.6;
    private const double LargeMm = 3.2;
    private const double ValueDrop = 3.3;

    private const int CacheLimit = 32;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(double, double), TitleBlock> Made = new();

    /// <summary>The names of the fields of the standard block (ISO 7200).</summary>
    public static ValueList<string> Fields { get; } =
    [
        "LegalOwner", "Title", "DocumentNumber", "Revision", "SheetNumber", "DateOfIssue",
        "CreatedBy", "CheckedBy", "ApprovedBy", "Language", "DocumentType",
    ];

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

    private static TitleBlock Build(double widthMm, double heightMm)
    {
        var sx = widthMm / DesignWidth;
        var sy = heightMm / DesignHeight;
        var elements = new List<FrameElement>
        {
            new RectangleElement { Id = "frame", X = 0, Y = 0, Width = widthMm, Height = heightMm, Pen = FramePen.Heavy, Filled = true },
        };

        void Line(double x1, double y1, double x2, double y2, FramePen pen) =>
            elements.Add(new LineElement { Id = $"line-{elements.Count}", X1 = x1 * sx, Y1 = y1 * sy, X2 = x2 * sx, Y2 = y2 * sy, Pen = pen });

        void Cell(double x, double y, double width, double height, string key, string value, double size)
        {
            var left = (x * sx) + Pad;
            var top = (y + height) * sy;
            var max = (width * sx) - (2 * Pad);
            elements.Add(new TextElement { Id = $"caption-{key}", X = left, Y = top - Pad, Text = "{caption." + key + "}", HeightMm = CaptionMm, MaxWidthMm = max, Role = PenRole.Caption });
            elements.Add(new TextElement { Id = $"value-{key}", X = left, Y = top - ValueDrop, Text = value, HeightMm = size, MaxWidthMm = max });
        }

        Line(40, 0, 40, 40, FramePen.Medium);
        Line(125, 0, 125, 40, FramePen.Medium);
        Line(0, 15, 40, 15, FramePen.Medium);
        Line(20, 0, 20, 15, FramePen.Thin);
        Line(40, 28, 125, 28, FramePen.Medium);
        Line(40, 13, 125, 13, FramePen.Medium);
        Line(82.5, 0, 82.5, 13, FramePen.Thin);
        Line(125, 28, 180, 28, FramePen.Medium);
        Line(125, 16, 180, 16, FramePen.Medium);

        Cell(0, 15, 40, 25, "LegalOwner", "{LegalOwner|Company|'DCAD'}", LargeMm);
        Cell(0, 0, 20, 15, "Revision", "{Revision|Rev.Index|'—'}", NormalMm);
        Cell(20, 0, 20, 15, "Date", "{DateOfIssue|Rev.Date|Date}", NormalMm);
        Cell(40, 28, 85, 12, "Project", "{ProjectName|Project.Name|'PROJECT'}", LargeMm);
        Cell(40, 13, 85, 15, "Title", "{Sheet.Title|Title|caption.DefaultTitle}", LargeMm);
        Cell(40, 0, 42.5, 13, "DrawnBy", "{CreatedBy|Sheet.DrawnBy|Project.Author}", NormalMm);
        Cell(82.5, 0, 42.5, 13, "CheckedBy", "{CheckedBy|Sheet.CheckedBy}", NormalMm);
        Cell(125, 28, 55, 12, "DocumentNumber", "{DocumentNumber|Project.Number|'001'}", LargeMm);
        Cell(125, 16, 55, 12, "Customer", "{Customer|'AUTOMOTIVE'}", NormalMm);
        Cell(125, 0, 55, 16, "Sheet", "{page}", LargeMm);

        return new TitleBlock { Id = Id, Description = "ISO 7200 title block", WidthMm = widthMm, HeightMm = heightMm, Elements = [.. elements], Fields = Fields };
    }
}
