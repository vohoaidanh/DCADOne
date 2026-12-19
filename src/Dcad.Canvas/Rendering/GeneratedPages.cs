// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// PG-15 / TB-10: the content dcad draws on a page by itself, as a table in the drawing area above the page's title blocks. A Contents page
/// lists the project's pages; a Device list page (SR-PAGE-13) its devices. A long list flows over the next page of the same kind. Derived
/// when drawn and never stored; the items belong to the page, so nothing of it is picked, moved or deleted.
/// </summary>
public static class GeneratedPages
{
    private const double Margin = 8;
    private const double TitleHeight = 5;
    private const double RowHeight = 6;
    private const double TextHeight = 2.8;
    private const double CellPad = 1;

    /// <summary>A table's column: the key of its caption and the share of the table's width it takes.</summary>
    private readonly record struct Column(string Caption, double Width);

    private static readonly Column[] PageColumns =
        [new("ContentsPage", 0.08), new("Description", 0.52), new("ContentsKind", 0.16), new("Revision", 0.09), new("Date", 0.15)];

    private static readonly Column[] DeviceColumns =
        [new("DeviceTag", 0.10), new("Description", 0.30), new("DeviceValue", 0.10), new("DevicePart", 0.20), new("DeviceMaker", 0.12), new("DeviceLocation", 0.10), new("DevicePages", 0.08)];

    /// <summary>The columns of Engine's device list (<see cref="ReportBuilder.DeviceList"/>) behind <see cref="DeviceColumns"/>.</summary>
    private static readonly string[] DeviceKeys = ["tag", "description", "value", "mpn", "maker", "location", "pages"];

    /// <summary>How many rows one page lists on <paramref name="frame"/>.</summary>
    public static int RowsPerPage(PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var (_, top, bottom) = Table(frame);
        return Math.Max(1, (int)Math.Floor((top - TitleHeight - Margin - RowHeight - bottom) / RowHeight));
    }

    /// <summary>What dcad draws on <paramref name="sheet"/> by itself; empty for a page the user draws.</summary>
    public static IEnumerable<RenderItem> Of(Sheet sheet, ProjectDocument document, IPartCatalog catalog, TitleBlockCaptions? captions = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var text = captions ?? TitleBlockCaptions.For(document.Settings.Print.Language);
        return sheet.Kind switch
        {
            SheetKind.Contents => Draw(sheet, document, text, "ContentsTitle", "ContentsMore", PageColumns, PageRows(document, text)),
            SheetKind.DeviceList => Draw(sheet, document, text, "DeviceListTitle", "DeviceListMore", DeviceColumns, DeviceRows(document, catalog)),
            _ => [],
        };
    }

    private static List<string[]> PageRows(ProjectDocument document, TitleBlockCaptions text) =>
    [
        .. document.Sheets.Values.OrderBy(s => s.Number).Select(page => new[]
        {
            page.Number.ToString(CultureInfo.InvariantCulture),
            page.Title,
            text.Text("Kind" + page.Kind.ToString()),
            page.TitleBlock.GetValueOrDefault("Revision") ?? string.Empty,
            page.TitleBlock.GetValueOrDefault("DateOfIssue") ?? string.Empty,
        }),
    ];

    /// <summary>The same list the Devices report exports, so the page and the file never disagree.</summary>
    private static List<string[]> DeviceRows(ProjectDocument document, IPartCatalog catalog)
    {
        var report = ReportBuilder.DeviceList(document, catalog);
        var at = DeviceKeys.Select(key => report.Columns.Select((c, i) => (c.Key, Index: i)).First(c => c.Key == key).Index).ToArray();
        return [.. report.Rows.Select(row => at.Select(i => row[i] as string ?? string.Empty).ToArray())];
    }

    private static List<RenderItem> Draw(Sheet sheet, ProjectDocument document, TitleBlockCaptions text, string titleKey, string moreKey, Column[] columns, List<string[]> all)
    {
        var items = new List<RenderItem>();
        if ((document.PlotFrames.GetValueOrDefault(sheet.PlotFrameId) ?? PlotFrameDefaults.Shipped.GetValueOrDefault(sheet.PlotFrameId)) is not { } frame)
        {
            return items;
        }

        // Pages of one kind may have frames of different sizes: a page starts where the ones before it end.
        var pages = document.Sheets.Values.Where(s => s.Kind == sheet.Kind).OrderBy(s => s.Number).ToList();
        var before = pages.TakeWhile(s => s.Id != sheet.Id)
            .Sum(s => (document.PlotFrames.GetValueOrDefault(s.PlotFrameId) ?? PlotFrameDefaults.Shipped.GetValueOrDefault(s.PlotFrameId)) is { } f ? RowsPerPage(f) : 0);
        var perPage = RowsPerPage(frame);
        var rows = all.Skip(before).Take(perPage).ToList();
        var left = pages.Count > 0 && pages[^1].Id == sheet.Id ? all.Count - before - perPage : 0; // what no page of this kind lists

        var owner = EntityRef.Of(sheet.Id);
        var (area, top, _) = Table(frame);
        var x0 = area.MinX + Margin;
        var width = area.Width - (2 * Margin);
        var y = top - TitleHeight - Margin;
        using var font = new SKFont(DrawingFonts.Regular, (float)TextHeight);

        Text(x0, top - (TitleHeight / 2), text.Text(titleKey), TitleHeight);
        Row([.. columns.Select(c => text.Text(c.Caption))]);
        rows.ForEach(Row);
        if (left > 0)
        {
            Text(x0 + CellPad, y - (RowHeight / 2), string.Format(CultureInfo.InvariantCulture, text.Text(moreKey), left));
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
                var room = columns[c].Width * width;
                if (cells[c].Length > 0)
                {
                    Text(x + CellPad, y - (RowHeight / 2), Fit(cells[c], room - (2 * CellPad), font));
                }

                x += room;
            }

            y -= RowHeight;
            var (from, to) = (new Point2(x0, y), new Point2(x0 + width, y));
            items.Add(new LineRenderItem { Owner = owner, Bounds = Rect2.FromCorners(from, to), From = from, To = to });
        }
    }

    /// <summary>The text, cut with an ellipsis where it would run into the next column.</summary>
    private static string Fit(string value, double roomMm, SKFont font)
    {
        if (font.MeasureText(value) <= roomMm)
        {
            return value;
        }

        const string Cut = "\u2026";
        var length = value.Length;
        while (length > 1 && font.MeasureText(value[..length].TrimEnd() + Cut) > roomMm)
        {
            length--;
        }

        return value[..length].TrimEnd() + Cut;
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
