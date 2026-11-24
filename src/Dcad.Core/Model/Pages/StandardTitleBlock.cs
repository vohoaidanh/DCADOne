// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// The title block every shipped template has (ISO 7200 fields, 180 x 40 mm), as the same data a company's own block is made
/// of (CR-34). Drawn in a 180 x 40 design space and scaled to the template's title block size, so the 175 x 35 block of
/// an A4 portrait page keeps its proportions. A template with no <see cref="SheetTemplate.Blocks"/> of its own gets this one.
/// </summary>
public static class StandardTitleBlock
{
    public const string Id = "titleblock";

    private const double DesignWidth = 180.0;
    private const double DesignHeight = 40.0;

    private const int CacheLimit = 32;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(double, double), CellBlock> Made = new();

    /// <summary>The standard block sized to <paramref name="widthMm"/> x <paramref name="heightMm"/>. A block is immutable, so one is made
    /// per size and shared: a page draws it on every frame.</summary>
    public static CellBlock Create(double widthMm = DesignWidth, double heightMm = DesignHeight)
    {
        if (Made.Count >= CacheLimit)
        {
            Made.Clear();
        }

        return Made.GetOrAdd((widthMm, heightMm), size => Build(size.Item1, size.Item2));
    }

    private static CellBlock Build(double widthMm, double heightMm)
    {
        var sx = widthMm / DesignWidth;
        var sy = heightMm / DesignHeight;

        // The design is written with y up from the bottom of the block (as drawn on paper); a block's own y runs down.
        double X(double x) => x * sx;
        double Y(double yFromBottom) => (DesignHeight - yFromBottom) * sy;

        BlockLine Vertical(double x, double fromBottom, double toBottom, BlockLineWeight weight) => new(X(x), Y(fromBottom), X(x), Y(toBottom), weight);
        BlockLine Horizontal(double y, double x1, double x2, BlockLineWeight weight) => new(X(x1), Y(y), X(x2), Y(y), weight);

        BlockCell Cell(double x, double yBottom, double width, double height, string key, string value, CellTextSize size, string fallback = "") => new()
        {
            X = X(x),
            Y = Y(yBottom + height),
            Width = width * sx,
            Height = height * sy,
            CaptionKey = key,
            Value = value,
            Fallback = fallback,
            Size = size,
        };

        return new CellBlock
        {
            Id = Id,
            Role = PageBlockRoles.TitleBlock,
            Width = widthMm,
            Height = heightMm,
            Lines =
            [
                Vertical(40, 0, 40, BlockLineWeight.Medium),
                Vertical(125, 0, 40, BlockLineWeight.Medium),
                Horizontal(15, 0, 40, BlockLineWeight.Medium),
                Vertical(20, 0, 15, BlockLineWeight.Thin),
                Horizontal(28, 40, 125, BlockLineWeight.Medium),
                Horizontal(13, 40, 125, BlockLineWeight.Medium),
                Vertical(82.5, 0, 13, BlockLineWeight.Thin),
                Horizontal(28, 125, 180, BlockLineWeight.Medium),
                Horizontal(16, 125, 180, BlockLineWeight.Medium),
            ],
            Cells =
            [
                Cell(0, 15, 40, 25, "LegalOwner", "{LegalOwner|Company}", CellTextSize.Large, "DCAD"),
                Cell(0, 0, 20, 15, "Revision", "{Revision|Rev.Index}", CellTextSize.Normal, "—"),
                Cell(20, 0, 20, 15, "Date", "{DateOfIssue|Rev.Date|Date}", CellTextSize.Normal),
                Cell(40, 28, 85, 12, "Project", "{ProjectName|Project.Name}", CellTextSize.Large, "PROJECT"),
                Cell(40, 13, 85, 15, "Title", "{Sheet.Title|Title|caption.DefaultTitle}", CellTextSize.Large),
                Cell(40, 0, 42.5, 13, "DrawnBy", "{CreatedBy|Sheet.DrawnBy|Project.Author}", CellTextSize.Normal),
                Cell(82.5, 0, 42.5, 13, "CheckedBy", "{CheckedBy|Sheet.CheckedBy}", CellTextSize.Normal),
                Cell(125, 28, 55, 12, "DocumentNumber", "{DocumentNumber|Project.Number}", CellTextSize.Large, "001"),
                Cell(125, 16, 55, 12, "Customer", "{Customer}", CellTextSize.Normal, "AUTOMOTIVE"),
                Cell(125, 0, 55, 16, "Sheet", "{page}", CellTextSize.Large),
            ],
        };
    }
}
