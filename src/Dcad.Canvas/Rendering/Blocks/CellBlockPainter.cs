// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>Draws a <see cref="CellBlock"/>: its frame, its lines, then each cell's caption (small, top left) and value below it.</summary>
public sealed class CellBlockPainter : IPageBlockPainter
{
    private const double CaptionMm = 1.6;
    private const double NormalMm = 2.6;
    private const double LargeMm = 3.2;

    public bool CanPaint(PageBlock block) => block is CellBlock;

    public void Paint(BlockPaintContext context, PageBlock block, Rect2 bounds)
    {
        ArgumentNullException.ThrowIfNull(context);
        var cells = (CellBlock)block;
        if (cells.Frame)
        {
            context.DrawFrame(bounds, fill: true, BlockLineWeight.Heavy);
        }

        foreach (var line in cells.Lines)
        {
            context.DrawLine(bounds, line);
        }

        if (!context.ShowText)
        {
            return;
        }

        foreach (var cell in cells.Cells)
        {
            DrawCell(context, bounds, cell);
        }
    }

    private static void DrawCell(BlockPaintContext context, Rect2 bounds, BlockCell cell)
    {
        var topLeft = context.ToScreen(bounds, cell.X, cell.Y);
        var bottomRight = context.ToScreen(bounds, cell.X + cell.Width, cell.Y + cell.Height);
        var box = new SKRect((float)topLeft.X, (float)topLeft.Y, (float)bottomRight.X, (float)bottomRight.Y);
        var zoom = (float)context.Viewport.Zoom;
        var pad = Math.Max(2f, 1.5f * zoom);
        var inner = new SKRect(box.Left + pad, box.Top, box.Right - pad, box.Bottom);

        var caption = context.Content.CaptionOf(cell);
        if (caption.Length > 0)
        {
            var font = context.Font(CaptionMm);
            var baseline = box.Top + pad - font.Metrics.Ascent;
            if (baseline < box.Bottom)
            {
                BlockText.DrawLine(context.Canvas, caption, inner, baseline, font, cell.Align, context.CaptionPaint);
            }
        }

        var value = context.Content.ValueOf(cell);
        if (value.Length > 0)
        {
            var font = cell.FontSizeMm is { } custom
                ? context.Font(custom)
                : cell.Size == CellTextSize.Large ? context.Font(LargeMm, 1.6f) : context.Font(NormalMm, 1.4f);
            var baseline = box.Top + (pad * 2.2f) - font.Metrics.Ascent;
            if (baseline <= box.Bottom)
            {
                BlockText.DrawLine(context.Canvas, value, inner, baseline, font, cell.Align, context.TextPaint);
            }
        }
    }
}
