// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>
/// Draws a <see cref="TableBlock"/>: a header, a fixed number of rows (the latest items of its source), the columns' values
/// wrapped and shrunk to fit their cells. An unknown source draws the form with empty rows.
/// </summary>
public sealed class TableBlockPainter : IPageBlockPainter
{
    private const double HeaderMm = 1.8;
    private const double RowMm = 2.2;
    private const float MinPixels = 1.0f;

    public bool CanPaint(PageBlock block) => block is TableBlock;

    public void Paint(BlockPaintContext context, PageBlock block, Rect2 bounds)
    {
        ArgumentNullException.ThrowIfNull(context);
        var table = (TableBlock)block with { Rows = Math.Clamp(((TableBlock)block).Rows, 0, TableBlock.MaxRows) };
        context.DrawFrame(bounds, fill: true, BlockLineWeight.Heavy);

        var width = table.WidthMm;
        var height = table.HeightMm;
        context.DrawLine(bounds, new BlockLine(0, table.HeaderHeightMm, width, table.HeaderHeightMm, BlockLineWeight.Medium));
        for (var i = 1; i < table.Rows; i++)
        {
            var y = table.HeaderHeightMm + (i * table.RowHeightMm);
            context.DrawLine(bounds, new BlockLine(0, y, width, y, BlockLineWeight.Thin));
        }

        var x = 0.0;
        var columnLeft = new List<double>();
        foreach (var column in table.Columns)
        {
            columnLeft.Add(x);
            x += column.WidthMm;
            if (x < width - 1e-9)
            {
                context.DrawLine(bounds, new BlockLine(x, 0, x, height, BlockLineWeight.Thin));
            }
        }

        if (!context.ShowText)
        {
            return;
        }

        for (var c = 0; c < table.Columns.Count; c++)
        {
            DrawText(context, bounds, columnLeft[c], 0, table.Columns[c], table.HeaderHeightMm, context.Content.HeaderOf(table.Columns[c]), HeaderMm, context.CaptionPaint);
        }

        var rows = ItemsToShow(context, table);
        for (var i = 0; i < rows.Count; i++)
        {
            var slot = table.FillFromBottom ? table.Rows - rows.Count + i : i;
            var top = table.HeaderHeightMm + (slot * table.RowHeightMm);
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var column = table.Columns[c];
                DrawText(context, bounds, columnLeft[c], top, column, table.RowHeightMm, context.Content.Evaluate(column.Value, rows[i]), RowMm, context.TextPaint);
            }
        }
    }

    /// <summary>The rows of the source that fit the table: the latest ones, newest first when the table says so.</summary>
    private static List<IReadOnlyDictionary<string, string>> ItemsToShow(BlockPaintContext context, TableBlock table)
    {
        var all = BlockTableSources.Find(table.Source)?.Rows(context.Content.Document, context.Content.Sheet) ?? [];
        var shown = all.Skip(Math.Max(0, all.Count - Math.Max(0, table.Rows))).ToList();
        if (table.NewestFirst)
        {
            shown.Reverse();
        }

        return shown;
    }

    private static void DrawText(BlockPaintContext context, Rect2 bounds, double left, double top, TableColumn column, double heightMm, string text, double sizeMm, SKPaint paint)
    {
        var topLeft = context.ToScreen(bounds, left, top);
        var bottomRight = context.ToScreen(bounds, left + column.WidthMm, top + heightMm);
        var pad = Math.Max(2f, 0.8f * (float)context.Viewport.Zoom);
        var box = new SKRect((float)topLeft.X + pad, (float)topLeft.Y, (float)bottomRight.X - pad, (float)bottomRight.Y);
        var size = Math.Max(MinPixels, (float)(sizeMm * context.Viewport.Zoom));
        BlockText.DrawWrapped(context.Canvas, text, box, size, Math.Max(MinPixels, size * 0.55f), column.Align, paint);
    }
}
