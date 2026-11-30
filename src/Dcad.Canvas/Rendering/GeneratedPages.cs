// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// PG-15 / TB-10: the content dcad draws on a page by itself. A Contents page lists the project's pages - number, description,
/// kind, revision, date - in the drawing area above its title blocks; a long list flows over the next Contents page. Derived
/// when drawn and never stored; the items belong to the page, so nothing of it is picked, moved or deleted.
/// </summary>
public static class GeneratedPages
{
    private const double Margin = 8;
    private const double TitleHeight = 5;
    private const double RowHeight = 6;
    private const double TextHeight = 2.8;

    /// <summary>The share of the table's width each column takes: page, description, kind, revision, date.</summary>
    private static readonly double[] Widths = [0.08, 0.52, 0.16, 0.09, 0.15];

    /// <summary>How many pages one Contents page lists on <paramref name="frame"/>.</summary>
    public static int RowsPerPage(PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var (_, top, bottom) = Table(frame);
        return Math.Max(1, (int)Math.Floor((top - TitleHeight - Margin - RowHeight - bottom) / RowHeight));
    }

    /// <summary>The list drawn on <paramref name="sheet"/>, a Contents page; empty for any other page.</summary>
    public static IEnumerable<RenderItem> Contents(Sheet sheet, ProjectDocument document, TitleBlockCaptions? captions = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(document);
        if (sheet.Kind != SheetKind.Contents
            || (document.PlotFrames.GetValueOrDefault(sheet.PlotFrameId) ?? PlotFrameDefaults.Shipped.GetValueOrDefault(sheet.PlotFrameId)) is not { } frame)
        {
            return [];
        }

        var text = captions ?? TitleBlockCaptions.For(document.Settings.Print.Language);
        var pages = document.Sheets.Values.OrderBy(s => s.Number).ToList();
        var contents = pages.Where(s => s.Kind == SheetKind.Contents).ToList();
        var perPage = RowsPerPage(frame);
        var index = contents.FindIndex(s => s.Id == sheet.Id);
        var rows = pages.Skip(index * perPage).Take(perPage).ToList();
        var left = index == contents.Count - 1 ? pages.Count - ((index + 1) * perPage) : 0; // what no Contents page lists

        var owner = EntityRef.Of(sheet.Id);
        var items = new List<RenderItem>();
        var (area, top, _) = Table(frame);
        var x0 = area.MinX + Margin;
        var width = area.Width - (2 * Margin);
        var y = top - TitleHeight - Margin;

        Text(x0, top - (TitleHeight / 2), text.Text("ContentsTitle"), TitleHeight);
        Row([text.Text("ContentsPage"), text.Text("Description"), text.Text("ContentsKind"), text.Text("Revision"), text.Text("Date")]);
        foreach (var page in rows)
        {
            Row(
            [
                page.Number.ToString(CultureInfo.InvariantCulture),
                page.Title,
                text.Text("Kind" + page.Kind.ToString()),
                page.TitleBlock.GetValueOrDefault("Revision") ?? string.Empty,
                page.TitleBlock.GetValueOrDefault("DateOfIssue") ?? string.Empty,
            ]);
        }

        if (left > 0)
        {
            Text(x0 + 1, y - (RowHeight / 2), string.Format(CultureInfo.InvariantCulture, text.Text("ContentsMore"), left));
        }

        return items;

        void Text(double x, double atY, string value, double height = TextHeight)
        {
            var at = new Point2(x, atY);
            items.Add(new TextRenderItem
            {
                Owner = owner,
                Bounds = SceneBuilder.TextBounds(at, value, height, Rotation.R0, HorizontalAlign.Left, VerticalAlign.Middle),
                Position = at,
                Text = value,
                HeightMm = height,
                VAlign = VerticalAlign.Middle,
            });
        }

        void Row(string[] cells)
        {
            var x = x0;
            for (var c = 0; c < cells.Length; c++)
            {
                if (cells[c].Length > 0)
                {
                    Text(x + 1, y - (RowHeight / 2), cells[c]);
                }

                x += Widths[c] * width;
            }

            y -= RowHeight;
            var (from, to) = (new Point2(x0, y), new Point2(x0 + width, y));
            items.Add(new LineRenderItem { Owner = owner, Bounds = Rect2.FromCorners(from, to), From = from, To = to });
        }
    }

    /// <summary>The drawing area, the table's top and the lowest a row may go (above the title blocks at the bottom).</summary>
    private static (Rect2 Area, double Top, double Bottom) Table(PlotFrame frame)
    {
        var f = frame.Format;
        var area = new Rect2(f.DrawingLeftMm, f.DrawingBottomMm, f.DrawingRightMm, f.DrawingTopMm);
        var blocks = frame.TitleBlocks.Select(frame.BoundsOf).Where(b => b.MinY <= area.MinY + 1).Select(b => b.MaxY);
        return (area, area.MaxY - Margin, blocks.DefaultIfEmpty(area.MinY).Max() + Margin);
    }
}
