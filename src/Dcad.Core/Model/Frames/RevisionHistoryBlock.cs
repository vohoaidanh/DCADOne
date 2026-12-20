// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// CR-35: a revision history - a header and a number of rows, newest first, each row's texts naming one revision with the indexed
/// expressions <c>{Revision[1].Rev}</c>, <c>.Date</c>, <c>.Author</c>, <c>.Description</c> (<c>[1]</c> is the newest, a row with no
/// revision is empty). It is a part of the title blocks dcad ships (<see cref="RevisionTitleBlock"/>, CR-52); it can also be a block of
/// its own. The same texts can be typed by hand; this only makes them quickly.
/// </summary>
public static class RevisionHistoryBlock
{
    public const string IdPrefix = "dcad/revision-history-";
    public const int MaxRows = 40;
    public const double RowHeightMm = 5.0;
    public const double HeaderHeightMm = 5.0;

    private const double PadMm = 1.5;
    private const double CaptionMm = 1.6;
    private const double TextMm = 2.6;
    private const double NarrowMm = 100.0;

    /// <summary>True when <paramref name="id"/> names a block this class made.</summary>
    public static bool IsRevisionHistory(string id) => id.StartsWith(IdPrefix, StringComparison.Ordinal);

    public static TitleBlock Create(int rows, double widthMm = 180.0)
    {
        rows = Math.Clamp(rows, 1, MaxRows);
        return new TitleBlock
        {
            Id = IdPrefix + rows,
            Description = "Revision history",
            WidthMm = widthMm,
            HeightMm = HeightOf(rows),
            Elements = [.. Draw(rows, widthMm, 0, 0)],
        };
    }

    /// <summary>The height of a history of <paramref name="rows"/> rows, its header included.</summary>
    internal static double HeightOf(int rows) => HeaderHeightMm + (rows * RowHeightMm);

    /// <summary>The history with its lower left corner at (<paramref name="left"/>, <paramref name="bottom"/>), each id after
    /// <paramref name="idPrefix"/>: a block of its own, or a part of a title block (CR-52).</summary>
    internal static IEnumerable<FrameElement> Draw(int rows, double widthMm, double left, double bottom, string idPrefix = "")
    {
        var height = HeightOf(rows);
        yield return new RectangleElement { Id = idPrefix + "frame", X = left, Y = bottom, Width = widthMm, Height = height, Pen = FramePen.Heavy, Filled = true };
        for (var row = 1; row <= rows; row++)
        {
            var y = bottom + (row * RowHeightMm);
            yield return new LineElement { Id = $"{idPrefix}row-line-{row}", X1 = left, Y1 = y, X2 = left + widthMm, Y2 = y, Pen = row == rows ? FramePen.Medium : FramePen.Thin };
        }

        var x = left;
        foreach (var (key, field, width) in ColumnsOf(widthMm))
        {
            if (x > left)
            {
                yield return new LineElement { Id = $"{idPrefix}column-line-{key}", X1 = x, Y1 = bottom, X2 = x, Y2 = bottom + height, Pen = FramePen.Thin };
            }

            yield return new TextElement
            {
                Id = $"{idPrefix}header-{key}",
                X = x + PadMm,
                Y = bottom + height - (HeaderHeightMm / 2),
                Anchor = TextAnchor.MiddleLeft,
                Text = "{caption." + key + "}",
                HeightMm = CaptionMm,
                MaxWidthMm = width - (2 * PadMm),
                Role = PenRole.Caption,
            };
            for (var row = 1; row <= rows; row++)
            {
                yield return new TextElement
                {
                    Id = $"{idPrefix}row{row}-{key}",
                    X = x + PadMm,
                    Y = bottom + height - HeaderHeightMm - ((row - 0.5) * RowHeightMm),
                    Anchor = TextAnchor.MiddleLeft,
                    Text = "{Revision[" + row + "]." + field + "}",
                    HeightMm = TextMm,
                    MaxWidthMm = width - (2 * PadMm),
                };
            }

            x += width;
        }
    }

    /// <summary>Index, date and author take what they need; what changed has the rest.</summary>
    private static (string Key, string Field, double Width)[] ColumnsOf(double widthMm)
    {
        var (index, date, author) = widthMm < NarrowMm ? (10.0, 18.0, 16.0) : (14.0, 22.0, 24.0);
        return [("Revision", "Rev", index), ("Date", "Date", date), ("Description", "Description", widthMm - index - date - author), ("Author", "Author", author)];
    }
}
