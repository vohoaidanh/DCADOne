// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// CR-35: a revision history - a header and a number of rows, newest first, each row's texts naming one revision with the indexed
/// expressions <c>{Revision[1].Rev}</c>, <c>.Date</c>, <c>.Author</c>, <c>.Description</c> (<c>[1]</c> is the newest, a row with no
/// revision is empty). Made as a title block of its own, so it is placed against the same corner as the title block above which it
/// sits and follows the paper when the margins change. The same texts can be typed by hand; this only makes them quickly.
/// </summary>
public static class RevisionHistoryBlock
{
    public const string IdPrefix = "dcad/revision-history-";
    public const int MaxRows = 40;
    public const double RowHeightMm = 5.0;
    public const double HeaderHeightMm = 5.0;

    private static readonly (string Key, string Field, double Width)[] Columns =
    [
        ("Revision", "Rev", 15), ("Date", "Date", 25), ("Author", "Author", 30), ("Description", "Description", 110),
    ];

    /// <summary>True when <paramref name="id"/> names a block this class made.</summary>
    public static bool IsRevisionHistory(string id) => id.StartsWith(IdPrefix, StringComparison.Ordinal);

    public static TitleBlock Create(int rows, double widthMm = 180.0)
    {
        rows = Math.Clamp(rows, 1, MaxRows);
        var height = HeaderHeightMm + (rows * RowHeightMm);
        var scale = widthMm / 180.0;
        var elements = new List<FrameElement>
        {
            new RectangleElement { Id = "frame", X = 0, Y = 0, Width = widthMm, Height = height, Pen = FramePen.Heavy, Filled = true },
        };

        void Line(double x1, double y1, double x2, double y2, FramePen pen) =>
            elements.Add(new LineElement { Id = $"line-{elements.Count}", X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Pen = pen });

        for (var row = 0; row <= rows; row++)
        {
            Line(0, row * RowHeightMm, widthMm, row * RowHeightMm, row == rows ? FramePen.Medium : FramePen.Thin);
        }

        var x = 0.0;
        for (var c = 0; c < Columns.Length; c++)
        {
            var (key, field, baseWidth) = Columns[c];
            var width = baseWidth * scale;
            if (c > 0)
            {
                Line(x, 0, x, height, FramePen.Medium);
            }

            elements.Add(new TextElement
            {
                Id = $"header-{key}",
                X = x + 1.5,
                Y = height - (HeaderHeightMm / 2),
                Anchor = TextAnchor.MiddleLeft,
                Text = "{caption." + key + "}",
                HeightMm = 1.6,
                MaxWidthMm = width - 3,
                Role = PenRole.Caption,
            });
            for (var row = 1; row <= rows; row++)
            {
                elements.Add(new TextElement
                {
                    Id = $"row{row}-{key}",
                    X = x + 1.5,
                    Y = height - HeaderHeightMm - ((row - 0.5) * RowHeightMm),
                    Anchor = TextAnchor.MiddleLeft,
                    Text = "{Revision[" + row + "]." + field + "}",
                    HeightMm = 2.6,
                    MaxWidthMm = width - 3,
                });
            }

            x += width;
        }

        return new TitleBlock { Id = IdPrefix + rows, Description = "Revision history", WidthMm = widthMm, HeightMm = height, Elements = [.. elements] };
    }
}
