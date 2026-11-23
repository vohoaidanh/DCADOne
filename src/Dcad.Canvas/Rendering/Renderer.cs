// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// Draws a <see cref="Scene"/> onto a plain <see cref="SKCanvas"/>. Stateless: the same code paints
/// the screen, a PNG, or a PDF page (<see cref="SKDocument"/>). See docs/03-architecture.md section 4.
/// Picture-caching per symbol definition (the perf note in section 4) is deferred until measured,
/// per the correctness-first rule in section 3.
/// </summary>
public static class Renderer
{
    private const float SegmentGripPixels = 6;
    private const float EndGripPixels = 7;
    private const double ColouredWireWidthMm = 0.5;
    private const double StripeDashMm = 3;
    private const float MinWireColourContrast = 0.15f;

    /// <summary>
    /// The paper, the grid on it (when <see cref="RenderOptions.GridStepMm"/> is set), then the sheet borders, zone
    /// headers with boundary tick marks, and an ISO 7200 title block, per the sheet's <see cref="SheetTemplate"/> (IEC 61082-1 / ISO 5457).
    /// </summary>
    public static void DrawFrame(
        SKCanvas canvas,
        Viewport viewport,
        SheetTemplate template,
        Sheet sheet,
        RenderOptions? options = null,
        ProjectDocument? document = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(sheet);
        var opts = options ?? RenderOptions.Default;
        var style = opts.Style;
        using var paperPaint = new SKPaint { Color = style.Paper, Style = SKPaintStyle.Fill };
        using var framePaint = StrokePaint(style.Frame, style.FrameWidthMm, viewport, opts);
        using var innerBorderPaint = StrokePaint(style.Frame, 0.35, viewport, opts);
        using var gridPaint = StrokePaint(style.ZoneLine, style.ZoneLineWidthMm, viewport, opts);
        using var textPaint = new SKPaint { Color = style.Text, IsAntialias = true };
        using var font = new SKFont(DrawingFonts.Regular, 3f * (float)viewport.Zoom);
        var showText = font.Size >= opts.MinTextPixelHeight;

        var corner1 = viewport.WorldToScreen(Point2.Origin);
        var corner2 = viewport.WorldToScreen(new Point2(template.WidthMm, template.HeightMm));
        var paper = SkRectFromCorners(corner1, corner2);
        canvas.DrawRect(paper, paperPaint);
        DrawGrid(canvas, viewport, template, opts);
        canvas.DrawRect(paper, framePaint);

        // Drawing borders (IEC 61082-1 / ISO 5457)
        var xMin = template.MarginLeftMm;
        var yMin = template.MarginBottomMm;
        var xMax = template.WidthMm - template.MarginRightMm;
        var yMax = template.HeightMm - template.MarginTopMm;

        var drawLeft = template.DrawingLeftMm;
        var drawBottom = template.DrawingBottomMm;
        var drawRight = template.DrawingRightMm;
        var drawTop = template.DrawingTopMm;

        // Outer margin border (0.5 mm)
        var outerBorderRect = SkRectFromCorners(
            viewport.WorldToScreen(new Point2(xMin, yMin)),
            viewport.WorldToScreen(new Point2(xMax, yMax)));
        canvas.DrawRect(outerBorderRect, framePaint);

        // Inner drawing border (0.35 mm)
        var innerBorderRect = SkRectFromCorners(
            viewport.WorldToScreen(new Point2(drawLeft, drawBottom)),
            viewport.WorldToScreen(new Point2(drawRight, drawTop)));
        canvas.DrawRect(innerBorderRect, innerBorderPaint);

        // Zone boundary ticks in the margin strip (no lines cutting through the drawing area)
        var columnWidth = template.ZoneColumns > 0 ? (drawRight - drawLeft) / template.ZoneColumns : 0;
        for (var c = 1; c < template.ZoneColumns; c++)
        {
            var x = drawLeft + c * columnWidth;
            // Bottom zone strip tick
            canvas.DrawLine(
                ToSk(viewport.WorldToScreen(new Point2(x, yMin))),
                ToSk(viewport.WorldToScreen(new Point2(x, drawBottom))),
                gridPaint);
            // Top zone strip tick
            canvas.DrawLine(
                ToSk(viewport.WorldToScreen(new Point2(x, drawTop))),
                ToSk(viewport.WorldToScreen(new Point2(x, yMax))),
                gridPaint);
        }

        var rowHeight = template.ZoneRows > 0 ? (drawTop - drawBottom) / template.ZoneRows : 0;
        for (var r = 1; r < template.ZoneRows; r++)
        {
            var y = drawBottom + r * rowHeight;
            // Left zone strip tick
            canvas.DrawLine(
                ToSk(viewport.WorldToScreen(new Point2(xMin, y))),
                ToSk(viewport.WorldToScreen(new Point2(drawLeft, y))),
                gridPaint);
            // Right zone strip tick
            canvas.DrawLine(
                ToSk(viewport.WorldToScreen(new Point2(drawRight, y))),
                ToSk(viewport.WorldToScreen(new Point2(xMax, y))),
                gridPaint);
        }

        // Zone header labels
        if (showText && template.ZoneColumns > 0 && template.ZoneRows > 0)
        {
            using var zoneFont = new SKFont(DrawingFonts.Regular, 2.2f * (float)viewport.Zoom);
            var metrics = zoneFont.Metrics;
            var textYOffset = (metrics.Ascent + metrics.Descent) / 2f;

            // Columns (1..N) along bottom and top strips
            for (var c = 0; c < template.ZoneColumns; c++)
            {
                var label = (c + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                var cx = drawLeft + (c + 0.5) * columnWidth;
                var textWidth = zoneFont.MeasureText(label);

                var pBottom = viewport.WorldToScreen(new Point2(cx, (yMin + drawBottom) / 2));
                canvas.DrawText(label, (float)pBottom.X - textWidth / 2f, (float)pBottom.Y - textYOffset, zoneFont, textPaint);

                var pTop = viewport.WorldToScreen(new Point2(cx, (drawTop + yMax) / 2));
                canvas.DrawText(label, (float)pTop.X - textWidth / 2f, (float)pTop.Y - textYOffset, zoneFont, textPaint);
            }

            // Rows (A..Z) top-to-bottom along left and right strips (IEC 61082)
            for (var r = 0; r < template.ZoneRows; r++)
            {
                var label = ((char)('A' + r)).ToString();
                var cy = drawTop - (r + 0.5) * rowHeight;
                var textWidth = zoneFont.MeasureText(label);

                var pLeft = viewport.WorldToScreen(new Point2((xMin + drawLeft) / 2, cy));
                canvas.DrawText(label, (float)pLeft.X - textWidth / 2f, (float)pLeft.Y - textYOffset, zoneFont, textPaint);

                var pRight = viewport.WorldToScreen(new Point2((drawRight + xMax) / 2, cy));
                canvas.DrawText(label, (float)pRight.X - textWidth / 2f, (float)pRight.Y - textYOffset, zoneFont, textPaint);
            }
        }

        if (template.HasTitleBlock)
        {
            DrawTitleBlock(canvas, viewport, template, sheet, document, opts, showText);
        }
    }

    private static void DrawTitleBlock(
        SKCanvas canvas,
        Viewport viewport,
        SheetTemplate template,
        Sheet sheet,
        ProjectDocument? document,
        RenderOptions opts,
        bool showText)
    {
        var tbBounds = template.TitleBlockBoundsMm;
        if (tbBounds.Width <= 0 || tbBounds.Height <= 0)
        {
            return;
        }

        var style = opts.Style;
        using var paperPaint = new SKPaint { Color = style.Paper, Style = SKPaintStyle.Fill };
        using var outerLinePaint = StrokePaint(style.Frame, 0.50, viewport, opts);
        using var midLinePaint = StrokePaint(style.Frame, 0.35, viewport, opts);
        using var thinLinePaint = StrokePaint(style.ZoneLine, 0.25, viewport, opts);
        using var textPaint = new SKPaint { Color = style.Text, IsAntialias = true };
        using var captionPaint = new SKPaint { Color = style.Caption, IsAntialias = true };

        var tbLeft = tbBounds.MinX;
        var tbBottom = tbBounds.MinY;
        var tbRight = tbBounds.MaxX;
        var tbTop = tbBounds.MaxY;
        var tbWidth = tbBounds.Width;
        var tbHeight = tbBounds.Height;

        var tbScreenRect = SkRectFromCorners(
            viewport.WorldToScreen(new Point2(tbLeft, tbBottom)),
            viewport.WorldToScreen(new Point2(tbRight, tbTop)));

        canvas.DrawRect(tbScreenRect, paperPaint);
        canvas.DrawRect(tbScreenRect, outerLinePaint);

        // Scale factors relative to 180 × 40 mm standard
        var sx = tbWidth / 180.0;
        var sy = tbHeight / 40.0;

        // Main column dividers
        var xCol1 = tbLeft + 40.0 * sx;
        var xCol2 = tbLeft + 125.0 * sx;

        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xCol1, tbBottom))),
            ToSk(viewport.WorldToScreen(new Point2(xCol1, tbTop))),
            midLinePaint);

        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xCol2, tbBottom))),
            ToSk(viewport.WorldToScreen(new Point2(xCol2, tbTop))),
            midLinePaint);

        // Column 1: Branding & Revision
        var yRev = tbBottom + 15.0 * sy;
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(tbLeft, yRev))),
            ToSk(viewport.WorldToScreen(new Point2(xCol1, yRev))),
            midLinePaint);

        var xRev = tbLeft + 20.0 * sx;
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xRev, tbBottom))),
            ToSk(viewport.WorldToScreen(new Point2(xRev, yRev))),
            thinLinePaint);

        // Column 2: Project & Sheet Information
        var yProj = tbBottom + 28.0 * sy;
        var yTitle = tbBottom + 13.0 * sy;
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xCol1, yProj))),
            ToSk(viewport.WorldToScreen(new Point2(xCol2, yProj))),
            midLinePaint);
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xCol1, yTitle))),
            ToSk(viewport.WorldToScreen(new Point2(xCol2, yTitle))),
            midLinePaint);

        var xSign = xCol1 + 42.5 * sx;
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xSign, tbBottom))),
            ToSk(viewport.WorldToScreen(new Point2(xSign, yTitle))),
            thinLinePaint);

        // Column 3: Doc & Sheet Pagination
        var yDocNo = tbBottom + 28.0 * sy;
        var yCust = tbBottom + 16.0 * sy;
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xCol2, yDocNo))),
            ToSk(viewport.WorldToScreen(new Point2(tbRight, yDocNo))),
            midLinePaint);
        canvas.DrawLine(
            ToSk(viewport.WorldToScreen(new Point2(xCol2, yCust))),
            ToSk(viewport.WorldToScreen(new Point2(tbRight, yCust))),
            midLinePaint);

        if (!showText)
        {
            return;
        }

        // Resolving variables with priority
        string Resolve(string fieldKey, string variableExpr, string? fallback = null)
        {
            if (sheet.TitleBlock.TryGetValue(fieldKey, out var tbVal) && !string.IsNullOrWhiteSpace(tbVal))
            {
                return tbVal;
            }

            var resolved = VariableResolver.Resolve(variableExpr, document, sheet);
            if (!string.IsNullOrEmpty(resolved) && !resolved.StartsWith("?{", StringComparison.Ordinal))
            {
                return resolved;
            }

            return fallback ?? string.Empty;
        }

        var company = Resolve("LegalOwner", "{Company}", "DCAD");
        var revIx = Resolve("Revision", "{Rev.Index}", "—");
        var revDate = Resolve("DateOfIssue", "{Rev.Date}", VariableResolver.Resolve("{Date}", document, sheet));
        var projName = Resolve("ProjectName", "{Project.Name}", document?.Meta.Name ?? "PROJECT");
        var captions = opts.Captions ?? TitleBlockCaptions.For(document?.Settings.Print.Language);
        var sheetTitle = !string.IsNullOrWhiteSpace(sheet.Title) ? sheet.Title : Resolve("Title", "{Sheet.Title}", captions.DefaultTitle);
        var drawnBy = Resolve("CreatedBy", "{Sheet.DrawnBy}", document?.Meta.Author ?? string.Empty);
        var checkedBy = Resolve("CheckedBy", "{Sheet.CheckedBy}", string.Empty);
        var docNo = Resolve("DocumentNumber", "{Project.Number}", "001");
        var customer = Resolve("Customer", "{Customer}", "AUTOMOTIVE");
        var page = captions.Page(sheet.Number, document?.Sheets.Count ?? 1);

        using var capFont = new SKFont(DrawingFonts.Regular, Math.Max(1.0f, 1.6f * (float)viewport.Zoom));
        using var valFont = new SKFont(DrawingFonts.Regular, Math.Max(1.4f, 2.6f * (float)viewport.Zoom));
        using var boldFont = new SKFont(DrawingFonts.Regular, Math.Max(1.6f, 3.2f * (float)viewport.Zoom));

        // Cell 1A: Company / Legal Owner
        DrawCell(canvas, viewport, tbLeft, yRev, 40.0 * sx, 25.0 * sy, captions.LegalOwner, company, boldFont, capFont, textPaint, captionPaint);

        // Cell 1B: Revision Index
        DrawCell(canvas, viewport, tbLeft, tbBottom, 20.0 * sx, 15.0 * sy, captions.Revision, revIx, valFont, capFont, textPaint, captionPaint);

        // Cell 1C: Revision / Issue Date
        DrawCell(canvas, viewport, xRev, tbBottom, 20.0 * sx, 15.0 * sy, captions.Date, revDate, valFont, capFont, textPaint, captionPaint);

        // Cell 2A: Project Name
        DrawCell(canvas, viewport, xCol1, yProj, 85.0 * sx, 12.0 * sy, captions.Project, projName, boldFont, capFont, textPaint, captionPaint);

        // Cell 2B: Sheet Title / Description
        DrawCell(canvas, viewport, xCol1, yTitle, 85.0 * sx, 15.0 * sy, captions.Title, sheetTitle, boldFont, capFont, textPaint, captionPaint);

        // Cell 2C: Drawn by
        DrawCell(canvas, viewport, xCol1, tbBottom, 42.5 * sx, 13.0 * sy, captions.DrawnBy, drawnBy, valFont, capFont, textPaint, captionPaint);

        // Cell 2D: Checked by
        DrawCell(canvas, viewport, xSign, tbBottom, 42.5 * sx, 13.0 * sy, captions.CheckedBy, checkedBy, valFont, capFont, textPaint, captionPaint);

        // Cell 3A: Document / Project Number
        DrawCell(canvas, viewport, xCol2, yDocNo, 55.0 * sx, 12.0 * sy, captions.DocumentNumber, docNo, boldFont, capFont, textPaint, captionPaint);

        // Cell 3B: Customer
        DrawCell(canvas, viewport, xCol2, yCust, 55.0 * sx, 12.0 * sy, captions.Customer, customer, valFont, capFont, textPaint, captionPaint);

        // Cell 3C: Sheet Pagination
        DrawCell(canvas, viewport, xCol2, tbBottom, 55.0 * sx, 16.0 * sy, captions.Sheet, page, boldFont, capFont, textPaint, captionPaint);
    }

    private static void DrawCell(
        SKCanvas canvas,
        Viewport viewport,
        double xMm,
        double yMm,
        double wMm,
        double hMm,
        string caption,
        string value,
        SKFont valFont,
        SKFont capFont,
        SKPaint valPaint,
        SKPaint capPaint)
    {
        var pTopLeft = viewport.WorldToScreen(new Point2(xMm, yMm + hMm));
        var pBottomRight = viewport.WorldToScreen(new Point2(xMm + wMm, yMm));

        var left = (float)pTopLeft.X;
        var top = (float)pTopLeft.Y;
        var right = (float)pBottomRight.X;
        var bottom = (float)pBottomRight.Y;
        var width = right - left;

        var padX = Math.Max(2f, 1.5f * (float)viewport.Zoom);
        var padY = Math.Max(2f, 1.5f * (float)viewport.Zoom);

        // Caption at top left
        if (!string.IsNullOrEmpty(caption))
        {
            var capMetrics = capFont.Metrics;
            var capY = top + padY - capMetrics.Ascent;
            if (capY < bottom)
            {
                canvas.DrawText(caption, left + padX, capY, capFont, capPaint);
            }
        }

        // Value text below caption
        if (!string.IsNullOrEmpty(value))
        {
            var valMetrics = valFont.Metrics;
            var valY = top + padY * 2.2f - valMetrics.Ascent;
            if (valY <= bottom)
            {
                var maxValWidth = width - padX * 2f;
                var textWidth = valFont.MeasureText(value);
                if (textWidth > maxValWidth && maxValWidth > 10f)
                {
                    var scale = maxValWidth / textWidth;
                    using var scaledFont = new SKFont(valFont.Typeface, valFont.Size * scale);
                    canvas.DrawText(value, left + padX, valY, scaledFont, valPaint);
                }
                else
                {
                    canvas.DrawText(value, left + padX, valY, valFont, valPaint);
                }
            }
        }
    }

    /// <summary>
    /// The grid (docs/ui CV-04): a dot per <see cref="RenderOptions.GridStepMm"/> on the visible part of the paper, the
    /// tenth steps stronger. Dots closer than <see cref="MinGridSpacingPixels"/> are thinned to every 2nd, 5th, 10th, 20th…,
    /// so the grid never turns into a fog and a frame never holds more dots than the screen has room for.
    /// </summary>
    public static void DrawGrid(SKCanvas canvas, Viewport viewport, SheetTemplate template, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        DrawGrid(canvas, viewport, new Rect2(0, 0, template.WidthMm, template.HeightMm), options);
    }

    /// <summary>The grid dots inside <paramref name="area"/> (a page: its paper; a drawing with no paper, such as the
    /// component editor's, CE-03: everything visible).</summary>
    public static void DrawGrid(SKCanvas canvas, Viewport viewport, Rect2 area, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var opts = options ?? RenderOptions.Default;
        if (opts.GridStepMm is not { } step || step <= 0)
        {
            return;
        }

        var visible = VisibleWorldRect(viewport, opts);
        var every = GridThinning(step, viewport.Zoom) * step;
        var firstX = (int)Math.Ceiling(Math.Max(visible.MinX, area.MinX) / every);
        var lastX = (int)Math.Floor(Math.Min(visible.MaxX, area.MaxX) / every);
        var firstY = (int)Math.Ceiling(Math.Max(visible.MinY, area.MinY) / every);
        var lastY = (int)Math.Floor(Math.Min(visible.MaxY, area.MaxY) / every);
        var columns = lastX - firstX + 1;
        var rows = lastY - firstY + 1;
        if (columns <= 0 || rows <= 0)
        {
            return;
        }

        var majorEvery = 10 * step;
        if (opts.GridLines)
        {
            DrawGridLines(canvas, viewport, area, every, firstX, lastX, firstY, lastY, IsMajor, opts);
            return;
        }

        // Every frame of a pan or zoom comes here, so the two arrays are sized once instead of grown and copied.
        var major = new SKPoint[MajorLines(firstX, lastX) * MajorLines(firstY, lastY)];
        var minor = new SKPoint[(columns * rows) - major.Length];
        var majors = 0;
        var minors = 0;
        for (var y = firstY; y <= lastY; y++)
        {
            for (var x = firstX; x <= lastX; x++)
            {
                var point = ToSk(viewport.WorldToScreen(new Point2(x * every, y * every)));
                if (IsMajor(x) && IsMajor(y))
                {
                    major[majors++] = point;
                }
                else
                {
                    minor[minors++] = point;
                }
            }
        }

        using var dot = new SKPaint { Color = opts.Style.GridDot, StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        canvas.DrawPoints(SKPointMode.Points, minor, dot);
        dot.Color = opts.Style.GridMajorDot;
        canvas.DrawPoints(SKPointMode.Points, major, dot);

        bool IsMajor(int index)
        {
            var steps = index * every / majorEvery;
            return Math.Abs(steps - Math.Round(steps)) < 1e-6;
        }

        int MajorLines(int first, int last)
        {
            var count = 0;
            for (var i = first; i <= last; i++)
            {
                count += IsMajor(i) ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>ST-04 *Grid style: Lines*: a thin line through every grid point, every tenth one darker.</summary>
    private static void DrawGridLines(SKCanvas canvas, Viewport viewport, Rect2 area, double every, int firstX, int lastX, int firstY, int lastY, Func<int, bool> isMajor, RenderOptions opts)
    {
        var top = viewport.WorldToScreen(new Point2(0, area.MinY)).Y;
        var bottom = viewport.WorldToScreen(new Point2(0, area.MaxY)).Y;
        var left = viewport.WorldToScreen(new Point2(area.MinX, 0)).X;
        var right = viewport.WorldToScreen(new Point2(area.MaxX, 0)).X;
        using var minor = new SKPaint { Color = opts.Style.GridDot.WithAlpha((byte)(opts.Style.GridDot.Alpha / 2)), StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        using var major = new SKPaint { Color = opts.Style.GridMajorDot.WithAlpha((byte)(opts.Style.GridMajorDot.Alpha / 2)), StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        for (var x = firstX; x <= lastX; x++)
        {
            var sx = (float)viewport.WorldToScreen(new Point2(x * every, 0)).X;
            canvas.DrawLine(sx, (float)top, sx, (float)bottom, isMajor(x) ? major : minor);
        }

        for (var y = firstY; y <= lastY; y++)
        {
            var sy = (float)viewport.WorldToScreen(new Point2(0, y * every)).Y;
            canvas.DrawLine((float)left, sy, (float)right, sy, isMajor(y) ? major : minor);
        }
    }

    /// <summary>
    /// D-94: the component editor's paper - a faint line every five grid steps (12.5 mm at 2.5 mm) while they are far
    /// enough apart, the grid dots, and a small cross at the origin, so a drawing is placed on something that looks like
    /// a sheet.
    /// </summary>
    public static void DrawBoard(SKCanvas canvas, Viewport viewport, RenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(options);
        if (options.GridStepMm is not { } step || step <= 0)
        {
            return;
        }

        var visible = VisibleWorldRect(viewport, options);
        var every = step * BoardLineSteps;
        if (every * viewport.Zoom >= MinGridSpacingPixels * 2)
        {
            using var line = new SKPaint { Color = options.Style.GridDot.WithAlpha(BoardLineAlpha), StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
            for (var i = (int)Math.Ceiling(visible.MinX / every); i <= (int)Math.Floor(visible.MaxX / every); i++)
            {
                var top = viewport.WorldToScreen(new Point2(i * every, visible.MaxY));
                var bottom = viewport.WorldToScreen(new Point2(i * every, visible.MinY));
                canvas.DrawLine(ToSk(top), ToSk(bottom), line);
            }

            for (var i = (int)Math.Ceiling(visible.MinY / every); i <= (int)Math.Floor(visible.MaxY / every); i++)
            {
                var left = viewport.WorldToScreen(new Point2(visible.MinX, i * every));
                var right = viewport.WorldToScreen(new Point2(visible.MaxX, i * every));
                canvas.DrawLine(ToSk(left), ToSk(right), line);
            }
        }

        DrawGrid(canvas, viewport, new Rect2(-1e6, -1e6, 1e6, 1e6), options);

        using var origin = new SKPaint { Color = options.Style.GridMajorDot, StrokeWidth = 1f, IsStroke = true, IsAntialias = false };
        var o = ToSk(viewport.WorldToScreen(Point2.Origin));
        const float Arm = 7f;
        canvas.DrawLine(o.X - Arm, o.Y, o.X + Arm, o.Y, origin);
        canvas.DrawLine(o.X, o.Y - Arm, o.X, o.Y + Arm, origin);
    }

    /// <summary>A board line every this many grid steps (D-94).</summary>
    public const int BoardLineSteps = 5;

    private const byte BoardLineAlpha = 0x60;

    /// <summary>The smallest distance between two grid dots on screen (CV-04).</summary>
    public const double MinGridSpacingPixels = 8;

    /// <summary>Which grid dots to draw: every one, or every 2nd, 5th, 10th, 20th… when they would be too close.</summary>
    public static int GridThinning(double stepMm, double zoom)
    {
        ReadOnlySpan<int> steps = [1, 2, 5];
        for (var scale = 1; scale < 1_000_000; scale *= 10)
        {
            foreach (var factor in steps)
            {
                if (stepMm * scale * factor * zoom >= MinGridSpacingPixels)
                {
                    return scale * factor;
                }
            }
        }

        return 1_000_000;
    }

    /// <summary>The base layer: every item in <paramref name="scene"/> visible in <paramref name="viewport"/>.</summary>
    public static void DrawBase(SKCanvas canvas, Viewport viewport, Scene scene, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        var opts = options ?? RenderOptions.Default;

        using var paints = new BasePaints(opts, viewport);
        List<SymbolTextRenderItem>? masked = null;
        foreach (var item in scene.Index.Query(VisibleWorldRect(viewport, opts)))
        {
            if (item is SymbolTextRenderItem { Mask: true } over)
            {
                (masked ??= []).Add(over); // CR-22: over everything else, so the paper behind it hides what it covers
                continue;
            }

            DrawItem(canvas, viewport, item, opts, paints);
        }

        foreach (var over in masked ?? [])
        {
            DrawItem(canvas, viewport, over, opts, paints);
        }
    }

    /// <summary>The overlay layer: every visible item owned by <paramref name="selected"/> drawn again over itself, wider and
    /// in the selection colour (VS-01); a text, which has no line to widen, gets a box.</summary>
    public static void DrawOverlay(SKCanvas canvas, Viewport viewport, Scene scene, IReadOnlySet<EntityRef> selected, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(selected);
        if (selected.Count == 0)
        {
            return;
        }

        var opts = options ?? RenderOptions.Default;
        var style = opts.Style;
        using var paints = new BasePaints(opts, viewport);
        using var halo = new SKPaint { Color = style.Selection, StrokeWidth = (float)HaloWidth(style.SymbolWidthMm, viewport, opts), IsStroke = true, IsAntialias = true };
        using var wireHalo = new SKPaint { Color = style.Selection, StrokeWidth = (float)HaloWidth(style.WireWidthMm, viewport, opts), IsStroke = true, IsAntialias = true };
        using var box = new SKPaint { Color = style.Selection, StrokeWidth = opts.MinStrokePixels + 0.5f, IsStroke = true, IsAntialias = true };
        foreach (var item in scene.Index.Query(VisibleWorldRect(viewport, opts)))
        {
            if (selected.Contains(item.Owner))
            {
                DrawHighlight(canvas, viewport, item, opts, paints, halo, wireHalo, box);
            }
        }
    }

    private static void DrawHighlight(SKCanvas canvas, Viewport viewport, RenderItem item, RenderOptions options, BasePaints paints, SKPaint halo, SKPaint wireHalo, SKPaint box)
    {
        switch (item)
        {
            case PinMarkerRenderItem or SymbolTextRenderItem or WireLabelRenderItem:
                break; // its symbol's or wire's highlight covers it
            case SymbolRefRenderItem symbolRef when HasDetail(symbolRef, viewport, options) && symbolRef.Symbol.Graphics.Any(g => g is not TextPrimitive):
                var place = new Placement(symbolRef.Position, symbolRef.Rotation, symbolRef.Mirrored);
                foreach (var primitive in symbolRef.Symbol.Graphics)
                {
                    if (primitive is not TextPrimitive)
                    {
                        DrawPrimitive(canvas, viewport, place, primitive, options, paints, halo);
                    }
                }

                break;
            case WireRenderItem:
                DrawShape(canvas, viewport, item, wireHalo, paints.Path);
                break;
            case LineRenderItem or PolylineRenderItem or ArcRenderItem or CircleRenderItem or RectRenderItem or OffSheetMarkerRenderItem:
                DrawShape(canvas, viewport, item, halo, paints.Path);
                break;
            case SheetGraphicRenderItem graphic:
                DrawPrimitive(canvas, viewport, Placement.Identity, graphic.Graphic.Primitive, options, paints, halo);
                break;
            default:
                canvas.DrawRect(BoundsOnScreen(item, viewport), box);
                break;
        }
    }

    /// <summary>The width of a selected line: its own plus the halo, the halo at least its minimum on screen (VS-01, VS-03).</summary>
    private static double HaloWidth(double lineWidthMm, Viewport viewport, RenderOptions options) =>
        Math.Max((lineWidthMm + options.Style.SelectionHaloMm) * viewport.Zoom, options.MinStrokePixels + options.Style.MinHaloPixels);

    /// <summary>The interaction layer: the active tool's preview geometry and the current snap marker.</summary>
    public static void DrawInteraction(SKCanvas canvas, Viewport viewport, InteractionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        DrawInteraction(canvas, viewport, state.Snapshot());
    }

    /// <summary>The interaction layer from a snapshot taken on the UI thread for the render thread.</summary>
    public static void DrawInteraction(SKCanvas canvas, Viewport viewport, InteractionFrame frame, RenderOptions? options = null, Scene? scene = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(frame);
        var style = (options ?? RenderOptions.Default).Style;
        if (frame.Hover is { } hover && scene is not null)
        {
            DrawHover(canvas, viewport, scene, hover, options ?? RenderOptions.Default);
            if (hover.Kind == EntityKind.Symbol && frame.HoverText is null)
            {
                // S9 (owner): the box of the symbol under the pointer, so it is clear what a press takes.
                foreach (var body in scene.ItemsOf(hover).OfType<SymbolRefRenderItem>())
                {
                    DrawTextBox(canvas, viewport, body.Bounds, style.Hover.WithAlpha(255), 3f);
                }
            }
        }

        DrawPinEmphasis(canvas, viewport, frame, scene, options ?? RenderOptions.Default);

        if (frame.PickedText is { } pick && scene is not null
            && scene.ItemsOf(pick.Owner).OfType<SymbolTextRenderItem>().FirstOrDefault(t => t.Field == pick.Field) is { } picked)
        {
            DrawTextBox(canvas, viewport, picked.Bounds, style.Selection, 2f); // CR-22: the text R turns
        }

        if (frame.HoverText is { } textBox)
        {
            DrawTextBox(canvas, viewport, textBox, style.Hover.WithAlpha(255), 2f); // a little outside the text: what a press takes
        }

        if (scene is not null && frame.Selected.Count > 0)
        {
            DrawWireGrips(canvas, viewport, scene, frame, options ?? RenderOptions.Default);
            DrawShapeGrips(canvas, viewport, scene, frame, options ?? RenderOptions.Default);
        }

        if (scene is not null)
        {
            DrawLocks(canvas, viewport, scene, frame, style);
        }

        if (frame.Ghost is { } inHand)
        {
            DrawGhosts(canvas, viewport, [inHand], options ?? RenderOptions.Default);
        }

        if (frame.Moving is { } moving)
        {
            DrawMoving(canvas, viewport, moving, options ?? RenderOptions.Default);
        }

        if (frame.GhostText is { } ghostText)
        {
            DrawGhostText(canvas, viewport, ghostText, options ?? RenderOptions.Default);
        }

        if (frame.ToolPreviews is { Count: > 0 } previews)
        {
            using var dash = SKPathEffect.CreateDash([4f, 4f], 0);
            using var ghost = new SKPaint { Color = style.Ghost, StrokeWidth = 1.5f, IsStroke = true, IsAntialias = true, PathEffect = dash };
            using var path = new SKPath();
            foreach (var p in previews)
            {
                if (p.Count > 1)
                {
                    path.Reset();
                    DrawPolyline(canvas, viewport, Placement.Identity, p, closed: false, ghost, path);
                }
            }
        }
        else if (frame.ToolPreview is { Count: > 0 } preview)
        {
            if (frame.ToolPreviewIsBox && preview.Count == 2)
            {
                DrawSelectionBox(canvas, viewport, preview[0], preview[1], style);
            }
            else
            {
                using var dash = SKPathEffect.CreateDash([4f, 4f], 0);
                using var ghost = new SKPaint { Color = style.Ghost, StrokeWidth = 1.5f, IsStroke = true, IsAntialias = true, PathEffect = dash };
                using var path = new SKPath();
                DrawPolyline(canvas, viewport, Placement.Identity, preview, closed: false, ghost, path);
            }
        }

        if (frame.Snap is { } snap)
        {
            using var snapPaint = new SKPaint { Color = style.Snap, StrokeWidth = 1.5f, IsStroke = true, IsAntialias = true };
            var screen = viewport.WorldToScreen(snap.WorldPoint);
            const float size = 5f;
            const float gridSize = 3f; // a small cross: the grid is the least of the snaps
            switch (snap.Kind)
            {
                case SnapKind.Pin:
                    canvas.DrawRect((float)screen.X - size, (float)screen.Y - size, size * 2, size * 2, snapPaint);
                    break;
                case SnapKind.Endpoint:
                    canvas.DrawCircle(ToSk(screen), size, snapPaint);
                    break;
                case SnapKind.OnSegment:
                    {
                        using var path = new SKPath();
                        path.MoveTo((float)screen.X - size, (float)screen.Y + size);
                        path.LineTo((float)screen.X + size, (float)screen.Y + size);
                        path.LineTo((float)screen.X, (float)screen.Y - size);
                        path.Close();
                        canvas.DrawPath(path, snapPaint);
                        break;
                    }
                case SnapKind.Grid:
                    canvas.DrawLine((float)screen.X - gridSize, (float)screen.Y, (float)screen.X + gridSize, (float)screen.Y, snapPaint);
                    canvas.DrawLine((float)screen.X, (float)screen.Y - gridSize, (float)screen.X, (float)screen.Y + gridSize, snapPaint);
                    break;
            }
        }
    }

    /// <summary>VS-05: a selected wire's grips, on screen at the same size at any zoom: white squares on its inner segments, circles on its ends, which also mark the pins it joins (WR-18).</summary>
    private static void DrawWireGrips(SKCanvas canvas, Viewport viewport, Scene scene, InteractionFrame frame, RenderOptions options)
    {
        SKPaint? fill = null;
        SKPaint? border = null;
        try
        {
            foreach (var wire in WireHandles.SelectedWires(scene, frame.Selected))
            {
                fill ??= new SKPaint { Color = SKColors.White, IsAntialias = true };
                border ??= new SKPaint { Color = options.Style.Selection, StrokeWidth = 1, IsStroke = true, IsAntialias = true };
                foreach (var handle in WireHandles.Of(wire))
                {
                    var at = viewport.WorldToScreen(handle.Position);
                    if (handle.IsEnd)
                    {
                        canvas.DrawCircle((float)at.X, (float)at.Y, EndGripPixels / 2, fill);
                        canvas.DrawCircle((float)at.X, (float)at.Y, EndGripPixels / 2, border);
                    }
                    else
                    {
                        var box = SKRect.Create((float)at.X - (SegmentGripPixels / 2), (float)at.Y - (SegmentGripPixels / 2), SegmentGripPixels, SegmentGripPixels);
                        canvas.DrawRect(box, fill);
                        canvas.DrawRect(box, border);
                    }
                }
            }
        }
        finally
        {
            fill?.Dispose();
            border?.Dispose();
        }
    }

    /// <summary>CR-32: a selected shape's grips - white squares on its corners, ends or points - at the same size at any zoom.</summary>
    private static void DrawShapeGrips(SKCanvas canvas, Viewport viewport, Scene scene, InteractionFrame frame, RenderOptions options)
    {
        SKPaint? fill = null;
        SKPaint? border = null;
        try
        {
            foreach (var handle in ShapeHandles.SelectedShapes(scene, frame.Selected).SelectMany(ShapeHandles.Of))
            {
                fill ??= new SKPaint { Color = SKColors.White, IsAntialias = true };
                border ??= new SKPaint { Color = options.Style.Selection, StrokeWidth = 1, IsStroke = true, IsAntialias = true };
                var at = viewport.WorldToScreen(handle.Position);
                var box = SKRect.Create((float)at.X - (SegmentGripPixels / 2), (float)at.Y - (SegmentGripPixels / 2), SegmentGripPixels, SegmentGripPixels);
                canvas.DrawRect(box, fill);
                canvas.DrawRect(box, border);
            }
        }
        finally
        {
            fill?.Dispose();
            border?.Dispose();
        }
    }

    /// <summary>VS-07: the symbol in hand at 50 % in the selection colour.</summary>
    private static void DrawGhosts(SKCanvas canvas, Viewport viewport, IReadOnlyList<GhostSymbol> ghosts, RenderOptions options)
    {
        using var paints = new BasePaints(options, viewport);
        paints.Text.Color = options.Style.Ghost; // its pin names and title are as much the ghost as its lines
        using var line = StrokePaint(options.Style.Ghost, options.Style.SymbolWidthMm, viewport, options);
        foreach (var ghost in ghosts)
        {
            var place = new Placement(ghost.Position, ghost.Rotation, ghost.Mirrored);
            foreach (var primitive in ghost.Symbol.Graphics)
            {
                DrawPrimitive(canvas, viewport, place, primitive, options, paints, line);
            }
        }
    }

    /// <summary>SE-03: the selection where a release would put it.</summary>
    private static void DrawMoving(SKCanvas canvas, Viewport viewport, MoveGhost moving, RenderOptions options)
    {
        DrawGhosts(canvas, viewport, moving.Symbols, options);
        using var line = StrokePaint(options.Style.Ghost, options.Style.SymbolWidthMm, viewport, options);
        using var path = new SKPath();
        foreach (var wire in moving.Wires)
        {
            DrawPolyline(canvas, viewport, Placement.Identity, wire, closed: false, line, path);
        }

        foreach (var box in moving.Boxes)
        {
            Point2[] corners = [new(box.MinX, box.MinY), new(box.MaxX, box.MinY), new(box.MaxX, box.MaxY), new(box.MinX, box.MaxY)];
            DrawPolyline(canvas, viewport, Placement.Identity, corners, closed: true, line, path);
        }
    }

    private static void DrawGhostText(SKCanvas canvas, Viewport viewport, GhostText ghostText, RenderOptions options)
    {
        if (string.IsNullOrEmpty(ghostText.Text))
        {
            return;
        }

        using var paints = new BasePaints(options, viewport);
        paints.Text.Color = options.Style.Ghost;
        DrawTextIfVisible(canvas, viewport, ghostText.Position, ghostText.Text, ghostText.HeightMm, options, paints, rotation: ghostText.Rotation);

        DrawTextBox(canvas, viewport, SceneBuilder.TextBounds(ghostText.Position, ghostText.Text, ghostText.HeightMm, ghostText.Rotation), options.Style.Ghost, 0);
    }

    /// <summary>The dashed box around a text - one in hand, or the symbol text under the pointer (CR-19) - <paramref name="marginPixels"/> outside it.</summary>
    private static void DrawTextBox(SKCanvas canvas, Viewport viewport, Rect2 box, SKColor colour, float marginPixels)
    {
        using var dash = SKPathEffect.CreateDash([3f, 3f], 0);
        using var paint = new SKPaint { Color = colour, StrokeWidth = 1f, IsStroke = true, IsAntialias = true, PathEffect = dash };
        var a = viewport.WorldToScreen(new Point2(box.MinX, box.MinY));
        var b = viewport.WorldToScreen(new Point2(box.MaxX, box.MaxY));
        canvas.DrawRect(
            SKRect.Create((float)Math.Min(a.X, b.X) - marginPixels, (float)Math.Min(a.Y, b.Y) - marginPixels, (float)Math.Abs(b.X - a.X) + (2 * marginPixels), (float)Math.Abs(b.Y - a.Y) + (2 * marginPixels)),
            paint);
    }

    private static float FreePinRadius(Viewport viewport, RenderOptions options) =>
        Math.Max((float)(DrawingStyle.UnconnectedPinDiameterMm / 2 * viewport.Zoom), options.PinMarkerRadius);

    /// <summary>SY-03: the wire tool's stronger free pins, and a ring on the pin under the pointer, at least <see cref="DrawingStyle.MinHoverPinPixels"/> across.</summary>
    private static void DrawPinEmphasis(SKCanvas canvas, Viewport viewport, InteractionFrame frame, Scene? scene, RenderOptions options)
    {
        if (frame.EmphasizeFreePins && scene is not null && viewport.Zoom >= options.MinPinMarkerZoom)
        {
            using var strong = StrokePaint(options.Style.UnconnectedPin, DrawingStyle.UnconnectedPinWidthMm, viewport, options);
            strong.StrokeWidth *= 2; // after the minimum on screen, or zoomed out it would be no stronger than the base marker
            foreach (var item in scene.Index.Query(VisibleWorldRect(viewport, options)))
            {
                if (item is PinMarkerRenderItem { Connected: false } pin)
                {
                    canvas.DrawCircle(ToSk(viewport.WorldToScreen(pin.Position)), FreePinRadius(viewport, options), strong);
                }
            }
        }

        if (frame.HoverPin is not null || frame.RingedPins is { Count: > 0 })
        {
            using var ring = StrokePaint(options.Style.Hover.WithAlpha(255), DrawingStyle.UnconnectedPinWidthMm, viewport, options);
            var radius = Math.Max((float)(DrawingStyle.HoverPinDiameterMm / 2 * viewport.Zoom), DrawingStyle.MinHoverPinPixels / 2);
            var rings = new List<Point2>(frame.RingedPins ?? []);
            if (frame.HoverPin is { } hovered)
            {
                rings.Add(hovered);
            }

            foreach (var pin in rings)
            {
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(pin)), radius, ring);
            }
        }
    }

    /// <summary>The item under the pointer (CV-10): a light outline, which never changes the selection.</summary>
    private static void DrawHover(SKCanvas canvas, Viewport viewport, Scene scene, EntityRef hover, RenderOptions options)
    {
        var style = options.Style;
        using var paints = new BasePaints(options, viewport);
        using var halo = HoverPaint(style.SymbolWidthMm);
        using var wireHalo = HoverPaint(style.WireWidthMm);
        using var box = new SKPaint { Color = style.Hover, StrokeWidth = options.MinStrokePixels + 0.5f, IsStroke = true, IsAntialias = true };
        foreach (var item in scene.ItemsOf(hover))
        {
            DrawHighlight(canvas, viewport, item, options, paints, halo, wireHalo, box);
        }

        SKPaint HoverPaint(double lineWidthMm) => new()
        {
            Color = style.Hover,
            StrokeWidth = (float)Math.Max((lineWidthMm + style.HoverHaloMm) * viewport.Zoom, options.MinStrokePixels + style.MinHaloPixels),
            IsStroke = true,
            IsAntialias = true,
        };
    }

    /// <summary>DP-G3: a 2 mm padlock at the upper right of a locked symbol that is selected or under the pointer; the
    /// interaction layer is never printed.</summary>
    private static void DrawLocks(SKCanvas canvas, Viewport viewport, Scene scene, InteractionFrame frame, DrawingStyle style)
    {
        IEnumerable<EntityRef> owners = frame.Hover is { } hover ? [.. frame.Selected, hover] : frame.Selected;
        using var paint = new SKPaint { Color = style.Selection, StrokeWidth = 1.2f, IsStroke = true, IsAntialias = true };
        using var fill = new SKPaint { Color = style.Selection, Style = SKPaintStyle.Fill, IsAntialias = true };
        foreach (var owner in owners.Where(o => o.Kind == EntityKind.Symbol).Distinct())
        {
            foreach (var symbol in scene.ItemsOf(owner).OfType<SymbolRefRenderItem>().Where(s => s.Locked))
            {
                var size = (float)Math.Max(2 * viewport.Zoom, 8);
                var corner = viewport.WorldToScreen(new Point2(symbol.Bounds.MaxX, symbol.Bounds.MinY));
                var left = (float)corner.X + 2;
                var bottom = (float)corner.Y - 2;
                var body = new SKRect(left, bottom - (size * 0.55f), left + size, bottom);
                canvas.DrawRoundRect(body, size * 0.1f, size * 0.1f, fill);
                var shackle = new SKRect(left + (size * 0.22f), bottom - size, left + (size * 0.78f), bottom - (size * 0.35f));
                canvas.DrawArc(shackle, 180, 180, false, paint);
            }
        }
    }

    /// <summary>Dragged to the right: a window, solid and blue; to the left: a crossing, dashed and green (VS-06).</summary>
    private static void DrawSelectionBox(SKCanvas canvas, Viewport viewport, Point2 start, Point2 end, DrawingStyle style)
    {
        var isWindow = start.X <= end.X;
        var color = isWindow ? style.Selection : style.Crossing;
        var rect = SkRectFromCorners(viewport.WorldToScreen(start), viewport.WorldToScreen(end));
        using var fill = new SKPaint { Color = DrawingStyle.SelectionBoxFill(color), Style = SKPaintStyle.Fill };
        canvas.DrawRect(rect, fill);
        using var dash = isWindow ? null : SKPathEffect.CreateDash([4f, 4f], 0);
        using var border = new SKPaint { Color = color, StrokeWidth = 1f, IsStroke = true, IsAntialias = true, PathEffect = dash };
        canvas.DrawRect(rect, border);
    }

    /// <summary>The world that can show on screen. An item's bounds run through its lines' centres, and a line true to
    /// scale is wide when zoomed in, so the view grows by half the widest line: a selected one.</summary>
    private static Rect2 VisibleWorldRect(Viewport viewport, RenderOptions options)
    {
        var a = viewport.ScreenToWorld(Point2.Origin);
        var b = viewport.ScreenToWorld(new Point2(viewport.ScreenWidth, viewport.ScreenHeight));
        var view = Rect2.FromCorners(a, b);
        var margin = HaloWidth(Math.Max(options.Style.SymbolWidthMm, options.Style.WireWidthMm), viewport, options) / 2 / viewport.Zoom;
        return new Rect2(view.MinX - margin, view.MinY - margin, view.MaxX + margin, view.MaxY + margin);
    }

    private static void DrawItem(SKCanvas canvas, Viewport viewport, RenderItem item, RenderOptions options, BasePaints paints)
    {
        switch (item)
        {
            case WireRenderItem { Colour: { } colour } coloured when !options.Monochrome && (HasContrast(colour, options.Style.Paper) || (coloured.Stripe is { } stripe && HasContrast(stripe, options.Style.Paper))):
                DrawColouredWire(canvas, viewport, coloured, colour, options, paints);
                break;
            case WireRenderItem:
                DrawShape(canvas, viewport, item, paints.WireStroke, paints.Path);
                break;
            case WireLabelRenderItem label:
                DrawWireLabel(canvas, viewport, label, options, paints);
                break;
            case LineRenderItem or PolylineRenderItem or ArcRenderItem or CircleRenderItem or RectRenderItem or OffSheetMarkerRenderItem:
                DrawShape(canvas, viewport, item, paints.SymbolStroke, paints.Path);
                break;
            case TextRenderItem text:
                DrawTextIfVisible(canvas, viewport, text.Position, text.Text, text.HeightMm, options, paints, text.Rotation, text.HAlign, text.VAlign, text.Bold, text.Italic, text.Framed);
                break;
            // DP-G3: a pin number is the smallest text beside a body; it goes at the symbol-detail threshold, before it touches it.
            case SymbolTextRenderItem { Kind: SymbolTextKind.PinNumber or SymbolTextKind.PinName } pinText when pinText.HeightMm * viewport.Zoom < options.MinSymbolDetailPixelHeight:
                break;
            case SymbolTextRenderItem symbolText:
                DrawSymbolText(canvas, viewport, symbolText, options, paints);
                break;
            case CrossReferenceRenderItem crossReference:
                var xrefPaint = (crossReference.IsUnresolved || crossReference.Text == "?") ? paints.ErrorText : null;
                DrawTextIfVisible(canvas, viewport, crossReference.Position, crossReference.Text, crossReference.HeightMm, options, paints, textPaint: xrefPaint);
                break;
            case LabelRenderItem label:
                DrawTextIfVisible(canvas, viewport, label.Position, label.Text, label.HeightMm, options, paints, rotation: label.Rotation);
                break;
            case SheetGraphicRenderItem graphic:
                DrawSheetGraphic(canvas, viewport, graphic, options, paints);
                break;
            case SymbolRefRenderItem symbolRef:
                DrawSymbol(canvas, viewport, symbolRef, options, paints);
                break;
            case PinMarkerRenderItem pin:
                if (options.ShowFreePinMarkers && !pin.Connected && viewport.Zoom >= options.MinPinMarkerZoom)
                {
                    canvas.DrawCircle(ToSk(viewport.WorldToScreen(pin.Position)), FreePinRadius(viewport, options), paints.PinStroke);
                }
                else if (options.ShowFreePinMarkers && pin.Connected && !pin.DrawnHere && viewport.Zoom >= options.MinPinMarkerZoom)
                {
                    // DP-G3: wired, but the wire is not drawn on this page - a grey ring of 1 mm, never printed.
                    canvas.DrawCircle(ToSk(viewport.WorldToScreen(pin.Position)), (float)Math.Max(0.5 * viewport.Zoom, 2), paints.NotDrawnPinStroke);
                }

                break;
            default:
                throw new NotSupportedException($"Unknown render item type: {item.GetType()}");
        }
    }

    /// <summary>The items that are only lines, in the given paint: their own, or a highlight.</summary>
    private static void DrawShape(SKCanvas canvas, Viewport viewport, RenderItem item, SKPaint paint, SKPath path)
    {
        switch (item)
        {
            case LineRenderItem line:
                canvas.DrawLine(ToSk(viewport.WorldToScreen(line.From)), ToSk(viewport.WorldToScreen(line.To)), paint);
                break;
            case PolylineRenderItem polyline:
                DrawPolyline(canvas, viewport, Placement.Identity, polyline.Points, polyline.Closed, paint, path);
                break;
            case ArcRenderItem arc:
                DrawArc(canvas, viewport, Placement.Identity, arc.Center, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg, paint, path);
                break;
            case CircleRenderItem circle:
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(circle.Center)), (float)(circle.Radius * viewport.Zoom), paint);
                break;
            case RectRenderItem rect:
                canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(rect.Corner1), viewport.WorldToScreen(rect.Corner2)), paint);
                break;
            case WireRenderItem wire:
                DrawPolyline(canvas, viewport, Placement.Identity, wire.Points, closed: false, paint, path);
                break;
            case OffSheetMarkerRenderItem offSheet:
                DrawOffSheetMarker(canvas, viewport, offSheet, paint);
                break;
        }
    }

    private static bool HasDetail(SymbolRefRenderItem symbolRef, Viewport viewport, RenderOptions options) =>
        Math.Abs(symbolRef.Bounds.Height) * viewport.Zoom >= options.MinSymbolDetailPixelHeight;

    private static SKRect BoundsOnScreen(RenderItem item, Viewport viewport) => SkRectFromCorners(
        viewport.WorldToScreen(new Point2(item.Bounds.MinX, item.Bounds.MinY)),
        viewport.WorldToScreen(new Point2(item.Bounds.MaxX, item.Bounds.MaxY)));

    private static void DrawSymbol(SKCanvas canvas, Viewport viewport, SymbolRefRenderItem symbolRef, RenderOptions options, BasePaints paints)
    {
        if (!HasDetail(symbolRef, viewport, options))
        {
            canvas.DrawRect(BoundsOnScreen(symbolRef, viewport), paints.SymbolStroke);
            return;
        }

        var place = new Placement(symbolRef.Position, symbolRef.Rotation, symbolRef.Mirrored);
        foreach (var primitive in symbolRef.Symbol.Graphics)
        {
            DrawPrimitive(canvas, viewport, place, primitive, options, paints, paints.SymbolStroke);
        }
    }

    private static void DrawPrimitive(SKCanvas canvas, Viewport viewport, in Placement place, Primitive primitive, RenderOptions options, BasePaints paints, SKPaint paint)
    {
        switch (primitive)
        {
            case LinePrimitive line:
                canvas.DrawLine(ToSk(viewport.WorldToScreen(place.ToWorld(line.From))), ToSk(viewport.WorldToScreen(place.ToWorld(line.To))), paint);
                break;
            case PolylinePrimitive polyline:
                DrawPolyline(canvas, viewport, place, polyline.Points, polyline.Closed, paint, paints.Path);
                break;
            case ArcPrimitive arc:
                DrawArc(canvas, viewport, place, arc.Center, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg, paint, paints.Path);
                break;
            case CirclePrimitive circle:
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(place.ToWorld(circle.Center))), (float)(circle.Radius * viewport.Zoom), paint);
                break;
            case RectanglePrimitive rect:
                canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(place.ToWorld(rect.Corner1)), viewport.WorldToScreen(place.ToWorld(rect.Corner2))), paint);
                break;
            case EllipsePrimitive ellipse:
                var center = ToSk(viewport.WorldToScreen(place.ToWorld(ellipse.Center)));
                canvas.DrawOval(center.X, center.Y, (float)(ellipse.RadiusX * viewport.Zoom), (float)(ellipse.RadiusY * viewport.Zoom), paint);
                break;
            case PathPrimitive svgPath:
                try
                {
                    using var p = SKPath.ParseSvgPathData(svgPath.Data);
                    if (p is not null)
                    {
                        canvas.DrawPath(p, paint);
                    }
                }
                catch
                {
                }

                break;
            case TextPrimitive text:
                DrawTextIfVisible(canvas, viewport, place.ToWorld(text.Position), text.Text, text.HeightMm, options, paints, text.Rotation, text.HAlign, text.VAlign);
                break;
            default:
                throw new NotSupportedException($"Unknown primitive type: {primitive.GetType()}");
        }
    }

    /// <summary>Samples the arc in local space before the placement and viewport transforms, so mirroring and rotation
    /// are handled uniformly (no angle-sign special-casing). Writes straight into the shared path: no allocation.</summary>
    private static void DrawArc(SKCanvas canvas, Viewport viewport, in Placement place, Point2 center, double radius, double startAngleDeg, double sweepAngleDeg, SKPaint paint, SKPath path)
    {
        const int segments = 32;
        path.Reset();
        for (var i = 0; i <= segments; i++)
        {
            var rad = (startAngleDeg + sweepAngleDeg * i / segments) * Math.PI / 180;
            var point = ToSk(viewport.WorldToScreen(place.ToWorld(new Point2(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad)))));
            if (i == 0)
            {
                path.MoveTo(point);
            }
            else
            {
                path.LineTo(point);
            }
        }

        canvas.DrawPath(path, paint);
    }

    /// <summary>Draws <paramref name="points"/> (local to <paramref name="place"/>) through the shared path, by index: no
    /// iterator, no array (this runs for every wire and symbol line of every frame).</summary>
    private static void DrawPolyline(SKCanvas canvas, Viewport viewport, in Placement place, IReadOnlyList<Point2> points, bool closed, SKPaint paint, SKPath path)
    {
        path.Reset();
        if (points.Count == 0)
        {
            return;
        }

        path.MoveTo(ToSk(viewport.WorldToScreen(place.ToWorld(points[0]))));
        for (var i = 1; i < points.Count; i++)
        {
            path.LineTo(ToSk(viewport.WorldToScreen(place.ToWorld(points[i]))));
        }

        if (closed)
        {
            path.Close();
        }

        canvas.DrawPath(path, paint);
    }

    /// <summary>XR-02: An off-sheet end drawn as an arrow flag (5 × 3 mm) pointing out of the page.</summary>
    private static void DrawOffSheetMarker(SKCanvas canvas, Viewport viewport, OffSheetMarkerRenderItem marker, SKPaint paint)
    {
        var (ux, uy, vx, vy) = marker.Direction switch
        {
            Direction.Left => (-1.0, 0.0, 0.0, 1.0),
            Direction.Right => (1.0, 0.0, 0.0, 1.0),
            Direction.Up => (0.0, 1.0, -1.0, 0.0),
            Direction.Down => (0.0, -1.0, 1.0, 0.0),
            _ => (1.0, 0.0, 0.0, 1.0),
        };

        var p = marker.Position;
        Point2[] pts =
        [
            new(p.X - vx * 1.5, p.Y - vy * 1.5),
            new(p.X + ux * 3.5 - vx * 1.5, p.Y + uy * 3.5 - vy * 1.5),
            new(p.X + ux * 5.0, p.Y + uy * 5.0),
            new(p.X + ux * 3.5 + vx * 1.5, p.Y + uy * 3.5 + vy * 1.5),
            new(p.X + vx * 1.5, p.Y + vy * 1.5),
        ];

        using var path = new SKPath();
        path.MoveTo(ToSk(viewport.WorldToScreen(pts[0])));
        for (var i = 1; i < pts.Length; i++)
        {
            path.LineTo(ToSk(viewport.WorldToScreen(pts[i])));
        }
        path.Close();

        canvas.DrawPath(path, paint);
    }

    /// <summary>WR-17: a colour close to the paper's would vanish, so a wire with no other colour keeps the ordinary line.</summary>
    private static SKColor ToColour(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static bool HasContrast(SKColor colour, SKColor paper) =>
        Math.Abs(Luminance(colour) - Luminance(paper)) >= MinWireColourContrast;

    private static float Luminance(SKColor c) => ((0.2126f * c.Red) + (0.7152f * c.Green) + (0.0722f * c.Blue)) / 255f;

    /// <summary>WR-17: 0.5 mm in the wire's colour; a second colour is a dash over it. A base the paper would hide is the drawing's own colour under its dash.</summary>
    private static void DrawColouredWire(SKCanvas canvas, Viewport viewport, WireRenderItem wire, SKColor colour, RenderOptions options, BasePaints paints)
    {
        DrawShape(canvas, viewport, wire, paints.ColouredWire(HasContrast(colour, options.Style.Paper) ? colour : options.Style.Wire), paints.Path);
        if (wire.Stripe is { } stripe)
        {
            DrawShape(canvas, viewport, wire, paints.WireStripe(stripe), paints.Path);
        }
    }

    private static void DrawWireLabel(SKCanvas canvas, Viewport viewport, WireLabelRenderItem label, RenderOptions options, BasePaints paints)
    {
        if (!label.Vertical)
        {
            DrawTextIfVisible(canvas, viewport, label.Position, label.Text, label.HeightMm, options, paints);
            return;
        }

        var at = viewport.WorldToScreen(label.Position);
        canvas.Save();
        canvas.RotateDegrees(-90, (float)at.X, (float)at.Y);
        DrawTextIfVisible(canvas, viewport, label.Position, label.Text, label.HeightMm, options, paints);
        canvas.Restore();
    }

    /// <summary>A fill colour as the grey of the same lightness (RP-01 black and white).</summary>
    private static SKColor Grey(uint rgb)
    {
        var level = (byte)Math.Round((0.299 * ((rgb >> 16) & 0xFF)) + (0.587 * ((rgb >> 8) & 0xFF)) + (0.114 * (rgb & 0xFF)));
        return new SKColor(level, level, level);
    }

    private static void DrawSheetGraphic(SKCanvas canvas, Viewport viewport, SheetGraphicRenderItem item, RenderOptions options, BasePaints paints)
    {
        var prim = item.Graphic.Primitive;
        var style = prim.Style;
        SKPaint strokePaint;
        var disposeStroke = false;
        if (style?.Stroke is not null || style?.StrokeWidthMm is not null || style?.Dash is not null)
        {
            var color = style?.Stroke is { } s && !options.Monochrome ? new SKColor((byte)((s >> 16) & 0xFF), (byte)((s >> 8) & 0xFF), (byte)(s & 0xFF)) : paints.SymbolStroke.Color;
            var width = style?.StrokeWidthMm ?? options.Style.SymbolWidthMm;
            strokePaint = StrokePaint(color, width, viewport, options);
            if (style?.Dash is { } dashStyle)
            {
                var zoom = (float)viewport.Zoom;
                float[] intervals = dashStyle switch
                {
                    DashStyle.Dash => [4f * zoom, 2f * zoom],
                    DashStyle.Dot => [1.5f * zoom, 1.5f * zoom],
                    DashStyle.DashDot => [4f * zoom, 2f * zoom, 1.5f * zoom, 2f * zoom],
                    _ => [],
                };
                if (intervals.Length > 0)
                {
                    strokePaint.PathEffect = SKPathEffect.CreateDash(intervals, 0);
                }
            }

            disposeStroke = true;
        }
        else
        {
            strokePaint = paints.SymbolStroke;
        }

        try
        {
            if (style?.Fill is { } fillRgb)
            {
                using var fillPaint = new SKPaint
                {
                    Color = options.Monochrome ? Grey(fillRgb) : new SKColor((byte)((fillRgb >> 16) & 0xFF), (byte)((fillRgb >> 8) & 0xFF), (byte)(fillRgb & 0xFF)),
                    IsStroke = false,
                    IsAntialias = true,
                };
                DrawPrimitiveFill(canvas, viewport, prim, fillPaint, paints.Path);
            }

            DrawPrimitive(canvas, viewport, Placement.Identity, prim, options, paints, strokePaint);
        }
        finally
        {
            if (disposeStroke)
            {
                strokePaint.Dispose();
            }
        }
    }

    private static void DrawPrimitiveFill(SKCanvas canvas, Viewport viewport, Primitive primitive, SKPaint fillPaint, SKPath path)
    {
        switch (primitive)
        {
            case RectanglePrimitive rect:
                canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(rect.Corner1), viewport.WorldToScreen(rect.Corner2)), fillPaint);
                break;
            case CirclePrimitive circle:
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(circle.Center)), (float)(circle.Radius * viewport.Zoom), fillPaint);
                break;
            case EllipsePrimitive ellipse:
                var center = ToSk(viewport.WorldToScreen(ellipse.Center));
                canvas.DrawOval(center.X, center.Y, (float)(ellipse.RadiusX * viewport.Zoom), (float)(ellipse.RadiusY * viewport.Zoom), fillPaint);
                break;
            case PolylinePrimitive polyline when polyline.Closed && polyline.Points.Count > 2:
                path.Rewind();
                path.MoveTo(ToSk(viewport.WorldToScreen(polyline.Points[0])));
                for (var i = 1; i < polyline.Points.Count; i++)
                {
                    path.LineTo(ToSk(viewport.WorldToScreen(polyline.Points[i])));
                }

                path.Close();
                canvas.DrawPath(path, fillPaint);
                break;
            case PathPrimitive svgPath:
                try
                {
                    using var p = SKPath.ParseSvgPathData(svgPath.Data);
                    if (p is not null)
                    {
                        canvas.DrawPath(p, fillPaint);
                    }
                }
                catch
                {
                }

                break;
        }
    }

    /// <summary>
    /// A symbol's text in its style (CR-21, CR-22): its font, weight and slant; a colour of its own as a wire's - not in monochrome,
    /// nor where it would vanish on the paper (black on dark); a frame around it; the paper behind it when it masks what is under.
    /// </summary>
    private static void DrawSymbolText(SKCanvas canvas, Viewport viewport, SymbolTextRenderItem text, RenderOptions options, BasePaints paints)
    {
        if (text.HeightMm * viewport.Zoom < options.MinTextPixelHeight)
        {
            return;
        }

        if (text.Mask)
        {
            var a = viewport.WorldToScreen(new Point2(text.Bounds.MinX, text.Bounds.MinY));
            var b = viewport.WorldToScreen(new Point2(text.Bounds.MaxX, text.Bounds.MaxY));
            var pad = (float)Math.Max(1, text.HeightMm * 0.15 * viewport.Zoom);
            var box = SkRectFromCorners(new Point2(a.X, a.Y), new Point2(b.X, b.Y));
            box.Inflate(pad, pad);
            paints.Paper.Color = options.Style.Paper;
            canvas.DrawRect(box, paints.Paper);
        }

        SKPaint? textPaint = null;
        if (text.Color is { } rgb && !options.Monochrome && HasContrast(ToColour(rgb), options.Style.Paper))
        {
            paints.ColouredText.Color = ToColour(rgb);
            textPaint = paints.ColouredText;
        }

        DrawTextIfVisible(canvas, viewport, text.Position, text.Text, text.HeightMm, options, paints, text.Rotation, bold: text.Bold, italic: text.Italic, framed: text.Frame, textPaint: textPaint, font: text.Font);
    }

    private static void DrawTextIfVisible(
        SKCanvas canvas,
        Viewport viewport,
        Point2 position,
        string text,
        double heightMm,
        RenderOptions options,
        BasePaints paints,
        Rotation rotation = Rotation.R0,
        HorizontalAlign hAlign = HorizontalAlign.Left,
        VerticalAlign vAlign = VerticalAlign.Baseline,
        bool bold = false,
        bool italic = false,
        bool framed = false,
        SKPaint? textPaint = null,
        string? font = null)
    {
        var screenHeight = (float)(heightMm * viewport.Zoom);
        if (screenHeight < options.MinTextPixelHeight || text.Length == 0)
        {
            return;
        }

        paints.Font.Size = screenHeight;
        // CR-21: one built-in face; bold and italic are made from it, the same on every machine and in the PDF.
        paints.Font.Typeface = DrawingFonts.For(font); // CR-22: one of the built-in fonts
        paints.Font.Embolden = bold;
        paints.Font.SkewX = italic ? -0.22f : 0f;

        var p = viewport.WorldToScreen(position);
        var textWidthMm = SceneBuilder.TextWidth(text, heightMm, font);
        var screenWidth = (float)(textWidthMm * viewport.Zoom);

        var ox = hAlign switch
        {
            HorizontalAlign.Center => -screenWidth / 2f,
            HorizontalAlign.Right => -screenWidth,
            _ => 0f,
        };

        var oy = vAlign switch
        {
            VerticalAlign.Top => screenHeight * 0.8f,
            VerticalAlign.Middle => screenHeight * 0.35f,
            _ => 0f,
        };

        canvas.Save();
        canvas.Translate((float)p.X, (float)p.Y);
        if (rotation != Rotation.R0)
        {
            canvas.RotateDegrees(-(float)((int)rotation * 90));
        }

        var paint = textPaint ?? paints.Text;
        canvas.DrawText(text, ox, oy, paints.Font, paint);

        if (framed)
        {
            var pad = Math.Max(2f, screenHeight * 0.15f);
            var frameRect = new SKRect(ox - pad, oy - screenHeight * 0.85f - pad, ox + screenWidth + pad, oy + screenHeight * 0.2f + pad);
            using var framePaint = new SKPaint
            {
                Color = paint.Color,
                IsStroke = true,
                StrokeWidth = paints.SymbolStroke.StrokeWidth,
                IsAntialias = true,
            };
            canvas.DrawRect(frameRect, framePaint);
        }

        canvas.Restore();
    }

    /// <summary>A line of the drawing: its width true to scale, never thinner than the options' minimum (VS-03).</summary>
    private static SKPaint StrokePaint(SKColor color, double widthMm, Viewport viewport, RenderOptions options) => new()
    {
        Color = color,
        StrokeWidth = (float)Math.Max(widthMm * viewport.Zoom, options.MinStrokePixels),
        IsStroke = true,
        IsAntialias = true,
    };

    private static SKPoint ToSk(Point2 p) => new((float)p.X, (float)p.Y);

    private static SKRect SkRectFromCorners(Point2 a, Point2 b) =>
        SKRect.Create((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y), (float)Math.Abs(b.X - a.X), (float)Math.Abs(b.Y - a.Y));

    /// <summary>Maps a symbol's local coordinates to world ones: mirror, then rotate, then move. A struct passed by
    /// reference, so drawing a symbol allocates no closure.</summary>
    private readonly struct Placement(Point2 position, Rotation rotation, bool mirrored)
    {
        public static Placement Identity => new(Point2.Origin, Rotation.R0, mirrored: false);

        public Point2 ToWorld(Point2 local) => (mirrored ? new Point2(-local.X, local.Y) : local).Rotate(rotation) + position;
    }

    /// <summary>
    /// The paints, font and scratch path of one <see cref="DrawBase"/> or <see cref="DrawOverlay"/> call, shared by all its items
    /// instead of allocated per item (measured ~11% of a 10k-item frame). Created per call, never
    /// cached across calls, so the renderer stays stateless and safe to use from several threads.
    /// </summary>
    private sealed class BasePaints(RenderOptions options, Viewport viewport) : IDisposable
    {
        public SKPaint SymbolStroke { get; } = StrokePaint(options.Style.SymbolBody, options.Style.SymbolWidthMm, viewport, options);

        public SKPaint PinStroke { get; } = StrokePaint(options.Style.UnconnectedPin, DrawingStyle.UnconnectedPinWidthMm, viewport, options);

        /// <summary>DP-G3: the grey ring of a pin wired but not drawn on this page.</summary>
        public SKPaint NotDrawnPinStroke { get; } = StrokePaint(options.Style.GridMajorDot, DrawingStyle.UnconnectedPinWidthMm, viewport, options);

        public SKPaint WireStroke { get; } = StrokePaint(options.Style.Wire, options.Style.WireWidthMm, viewport, options);

        public SKPaint Text { get; } = new() { Color = options.Style.Text, IsAntialias = true };

        public SKPaint ErrorText { get; } = new() { Color = options.Style.Error, IsAntialias = true };

        /// <summary>CR-21: a symbol text in a colour of its own; the colour is set per text.</summary>
        public SKPaint ColouredText { get; } = new() { IsAntialias = true };

        /// <summary>CR-22: the paper behind a masking text.</summary>
        public SKPaint Paper { get; } = new() { Style = SKPaintStyle.Fill };

        public SKFont Font { get; } = new(DrawingFonts.Regular);

        public SKPath Path { get; } = new();

        private Dictionary<SKColor, SKPaint>? ColouredWires { get; set; }

        private Dictionary<SKColor, SKPaint>? WireStripes { get; set; }

        private SKPathEffect? StripeDash { get; set; }

        /// <summary>One paint per colour in use, not per wire.</summary>
        public SKPaint ColouredWire(SKColor colour)
        {
            var paints = ColouredWires ??= [];
            if (!paints.TryGetValue(colour, out var paint))
            {
                paint = StrokePaint(colour, ColouredWireWidthMm, viewport, options);
                paints.Add(colour, paint);
            }

            return paint;
        }

        public SKPaint WireStripe(SKColor colour)
        {
            var paints = WireStripes ??= [];
            if (!paints.TryGetValue(colour, out var paint))
            {
                var dash = (float)(StripeDashMm * viewport.Zoom);
                StripeDash ??= SKPathEffect.CreateDash([dash, dash], 0);
                paint = StrokePaint(colour, ColouredWireWidthMm, viewport, options);
                paint.PathEffect = StripeDash;
                paints.Add(colour, paint);
            }

            return paint;
        }

        public void Dispose()
        {
            foreach (var paint in (ColouredWires?.Values ?? Enumerable.Empty<SKPaint>()).Concat(WireStripes?.Values ?? Enumerable.Empty<SKPaint>()))
            {
                paint.Dispose();
            }

            StripeDash?.Dispose();
            SymbolStroke.Dispose();
            PinStroke.Dispose();
            NotDrawnPinStroke.Dispose();
            WireStroke.Dispose();
            Text.Dispose();
            ErrorText.Dispose();
            ColouredText.Dispose();
            Paper.Dispose();
            Font.Dispose();
            Path.Dispose();
        }
    }
}
