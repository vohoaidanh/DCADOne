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
    /// <summary>Sheet border, zone grid and a minimal title block, per the sheet's <see cref="SheetTemplate"/>.</summary>
    public static void DrawFrame(SKCanvas canvas, Viewport viewport, SheetTemplate template, Sheet sheet, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(sheet);
        var opts = options ?? RenderOptions.Default;

        using var framePaint = new SKPaint { Color = SKColors.Black, StrokeWidth = opts.FrameStrokeWidth, IsStroke = true, IsAntialias = true };
        using var gridPaint = new SKPaint { Color = SKColors.Gray, StrokeWidth = opts.ZoneGridStrokeWidth, IsStroke = true, IsAntialias = true };
        using var textPaint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var font = new SKFont { Size = 3f * (float)viewport.Zoom };

        var corner1 = viewport.WorldToScreen(Point2.Origin);
        var corner2 = viewport.WorldToScreen(new Point2(template.WidthMm, template.HeightMm));
        canvas.DrawRect(SkRectFromCorners(corner1, corner2), framePaint);

        var columnWidth = template.WidthMm / template.ZoneColumns;
        for (var c = 1; c < template.ZoneColumns; c++)
        {
            var x = c * columnWidth;
            canvas.DrawLine(ToSk(viewport.WorldToScreen(new Point2(x, 0))), ToSk(viewport.WorldToScreen(new Point2(x, template.HeightMm))), gridPaint);
        }

        var rowHeight = template.HeightMm / template.ZoneRows;
        for (var r = 1; r < template.ZoneRows; r++)
        {
            var y = r * rowHeight;
            canvas.DrawLine(ToSk(viewport.WorldToScreen(new Point2(0, y))), ToSk(viewport.WorldToScreen(new Point2(template.WidthMm, y))), gridPaint);
        }

        for (var c = 0; c < template.ZoneColumns; c++)
        {
            var label = (c + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var p = viewport.WorldToScreen(new Point2((c + 0.5) * columnWidth, rowHeight * 0.3));
            canvas.DrawText(label, (float)p.X, (float)p.Y, font, textPaint);
        }

        for (var r = 0; r < template.ZoneRows; r++)
        {
            var label = ((char)('A' + r)).ToString();
            var p = viewport.WorldToScreen(new Point2(columnWidth * 0.3, template.HeightMm - (r + 0.5) * rowHeight));
            canvas.DrawText(label, (float)p.X, (float)p.Y, font, textPaint);
        }

        DrawTitleBlock(canvas, viewport, template, sheet, font, textPaint, framePaint);
    }

    private static void DrawTitleBlock(SKCanvas canvas, Viewport viewport, SheetTemplate template, Sheet sheet, SKFont font, SKPaint textPaint, SKPaint framePaint)
    {
        var fields = template.TitleBlockFields.Where(f => sheet.TitleBlock.ContainsKey(f)).ToList();
        if (fields.Count == 0)
        {
            return;
        }

        const double lineHeightMm = 4;
        var width = Math.Min(template.WidthMm * 0.3, 180);
        var height = fields.Count * lineHeightMm + 2;
        var left = template.WidthMm - width;

        canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(new Point2(left, 0)), viewport.WorldToScreen(new Point2(template.WidthMm, height))), framePaint);

        for (var i = 0; i < fields.Count; i++)
        {
            var y = height - (i + 0.7) * lineHeightMm;
            var text = $"{fields[i]}: {sheet.TitleBlock[fields[i]]}";
            var p = viewport.WorldToScreen(new Point2(left + 2, y));
            canvas.DrawText(text, (float)p.X, (float)p.Y, font, textPaint);
        }
    }

    /// <summary>The base layer: every item in <paramref name="scene"/> visible in <paramref name="viewport"/>.</summary>
    public static void DrawBase(SKCanvas canvas, Viewport viewport, Scene scene, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        var opts = options ?? RenderOptions.Default;

        using var paints = new BasePaints(opts);
        foreach (var item in scene.Index.Query(VisibleWorldRect(viewport)))
        {
            DrawItem(canvas, viewport, item, opts, paints);
        }
    }

    /// <summary>The overlay layer: a highlight box around every visible item owned by <paramref name="selected"/>.</summary>
    public static void DrawOverlay(SKCanvas canvas, Viewport viewport, Scene scene, IReadOnlySet<RenderOwner> selected)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(selected);
        if (selected.Count == 0)
        {
            return;
        }

        using var highlightPaint = new SKPaint { Color = SKColors.DodgerBlue, StrokeWidth = 1.5f, IsStroke = true, IsAntialias = true };
        foreach (var item in scene.Index.Query(VisibleWorldRect(viewport)))
        {
            if (!selected.Contains(item.Owner))
            {
                continue;
            }

            var a = viewport.WorldToScreen(new Point2(item.Bounds.MinX, item.Bounds.MinY));
            var b = viewport.WorldToScreen(new Point2(item.Bounds.MaxX, item.Bounds.MaxY));
            canvas.DrawRect(SkRectFromCorners(a, b), highlightPaint);
        }
    }

    /// <summary>The interaction layer: the active tool's preview geometry and the current snap marker.</summary>
    public static void DrawInteraction(SKCanvas canvas, Viewport viewport, InteractionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        DrawInteraction(canvas, viewport, state.Snap, state.ToolPreview);
    }

    /// <summary>The interaction layer from plain values, e.g. a snapshot taken on the UI thread for the render thread.</summary>
    public static void DrawInteraction(SKCanvas canvas, Viewport viewport, SnapResult? snapResult, IReadOnlyList<Point2>? toolPreview)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        if (toolPreview is { Count: > 0 } preview)
        {
            using var dash = SKPathEffect.CreateDash([4f, 4f], 0);
            using var previewPaint = new SKPaint
            {
                Color = SKColors.DarkGreen,
                StrokeWidth = 1.5f,
                IsStroke = true,
                IsAntialias = true,
                PathEffect = dash,
            };

            if (preview.Count == 2)
            {
                var p1 = viewport.WorldToScreen(preview[0]);
                var p2 = viewport.WorldToScreen(preview[1]);
                canvas.DrawRect(SkRectFromCorners(p1, p2), previewPaint);
            }
            else
            {
                using var path = new SKPath();
                DrawPolyline(canvas, viewport, Placement.Identity, preview, closed: false, previewPaint, path);
            }
        }

        if (snapResult is { } snap)
        {
            using var snapPaint = new SKPaint { Color = SKColors.OrangeRed, StrokeWidth = 1.5f, IsStroke = true, IsAntialias = true };
            var screen = viewport.WorldToScreen(snap.WorldPoint);
            const float size = 5f;
            switch (snap.Kind)
            {
                case SnapKind.Pin:
                    canvas.DrawCircle(ToSk(screen), size, snapPaint);
                    break;
                case SnapKind.Endpoint:
                    canvas.DrawRect((float)screen.X - size, (float)screen.Y - size, size * 2, size * 2, snapPaint);
                    break;
                case SnapKind.Midpoint:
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
                    canvas.DrawLine((float)screen.X - size, (float)screen.Y, (float)screen.X + size, (float)screen.Y, snapPaint);
                    canvas.DrawLine((float)screen.X, (float)screen.Y - size, (float)screen.X, (float)screen.Y + size, snapPaint);
                    break;
            }
        }
    }

    private static Rect2 VisibleWorldRect(Viewport viewport)
    {
        var a = viewport.ScreenToWorld(Point2.Origin);
        var b = viewport.ScreenToWorld(new Point2(viewport.ScreenWidth, viewport.ScreenHeight));
        return Rect2.FromCorners(a, b);
    }

    private static void DrawItem(SKCanvas canvas, Viewport viewport, RenderItem item, RenderOptions options, BasePaints paints)
    {
        switch (item)
        {
            case LineRenderItem line:
                canvas.DrawLine(ToSk(viewport.WorldToScreen(line.From)), ToSk(viewport.WorldToScreen(line.To)), paints.SymbolStroke);
                break;
            case PolylineRenderItem polyline:
                DrawPolyline(canvas, viewport, Placement.Identity, polyline.Points, polyline.Closed, paints.SymbolStroke, paints.Path);
                break;
            case ArcRenderItem arc:
                DrawArc(canvas, viewport, Placement.Identity, arc.Center, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg, paints.SymbolStroke, paints.Path);
                break;
            case CircleRenderItem circle:
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(circle.Center)), (float)(circle.Radius * viewport.Zoom), paints.SymbolStroke);
                break;
            case RectRenderItem rect:
                canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(rect.Corner1), viewport.WorldToScreen(rect.Corner2)), paints.SymbolStroke);
                break;
            case TextRenderItem text:
                DrawTextIfVisible(canvas, viewport, text.Position, text.Text, text.HeightMm, options, paints);
                break;
            case CrossReferenceRenderItem crossReference:
                DrawTextIfVisible(canvas, viewport, crossReference.Position, crossReference.Text, crossReference.HeightMm, options, paints);
                break;
            case LabelRenderItem label:
                DrawTextIfVisible(canvas, viewport, label.Position, label.Text, 2.5, options, paints);
                break;
            case SymbolRefRenderItem symbolRef:
                DrawSymbol(canvas, viewport, symbolRef, options, paints);
                break;
            case PinMarkerRenderItem pin:
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(pin.Position)), options.PinMarkerRadius, paints.Fill);
                break;
            case WireRenderItem wire:
                DrawPolyline(canvas, viewport, Placement.Identity, wire.Points, closed: false, paints.WireStroke, paints.Path);
                break;
            case OffSheetMarkerRenderItem offSheet:
                DrawOffSheetMarker(canvas, viewport, offSheet, paints.WireStroke);
                break;
            default:
                throw new NotSupportedException($"Unknown render item type: {item.GetType()}");
        }
    }

    private static void DrawSymbol(SKCanvas canvas, Viewport viewport, SymbolRefRenderItem symbolRef, RenderOptions options, BasePaints paints)
    {
        var screenHeight = Math.Abs(symbolRef.Bounds.Height) * viewport.Zoom;
        if (screenHeight < options.MinSymbolDetailPixelHeight)
        {
            var a = viewport.WorldToScreen(new Point2(symbolRef.Bounds.MinX, symbolRef.Bounds.MinY));
            var b = viewport.WorldToScreen(new Point2(symbolRef.Bounds.MaxX, symbolRef.Bounds.MaxY));
            canvas.DrawRect(SkRectFromCorners(a, b), paints.SymbolStroke);
            return;
        }

        var place = new Placement(symbolRef.Position, symbolRef.Rotation, symbolRef.Mirrored);
        foreach (var primitive in symbolRef.Symbol.Graphics)
        {
            DrawPrimitive(canvas, viewport, place, primitive, options, paints);
        }
    }

    private static void DrawPrimitive(SKCanvas canvas, Viewport viewport, in Placement place, Primitive primitive, RenderOptions options, BasePaints paints)
    {
        var paint = paints.SymbolStroke;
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
            case TextPrimitive text:
                DrawTextIfVisible(canvas, viewport, place.ToWorld(text.Position), text.Text, text.HeightMm, options, paints);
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

    private static void DrawOffSheetMarker(SKCanvas canvas, Viewport viewport, OffSheetMarkerRenderItem marker, SKPaint paint)
    {
        const double armMm = 3;
        var offset = marker.Direction switch
        {
            Direction.Left => new Point2(-armMm, 0),
            Direction.Right => new Point2(armMm, 0),
            Direction.Up => new Point2(0, armMm),
            Direction.Down => new Point2(0, -armMm),
            _ => new Point2(armMm, 0),
        };
        canvas.DrawLine(ToSk(viewport.WorldToScreen(marker.Position)), ToSk(viewport.WorldToScreen(marker.Position + offset)), paint);
    }

    private static void DrawTextIfVisible(SKCanvas canvas, Viewport viewport, Point2 position, string text, double heightMm, RenderOptions options, BasePaints paints)
    {
        var screenHeight = (float)(heightMm * viewport.Zoom);
        if (screenHeight < options.MinTextPixelHeight || text.Length == 0)
        {
            return;
        }

        paints.Font.Size = screenHeight;
        var p = viewport.WorldToScreen(position);
        canvas.DrawText(text, (float)p.X, (float)p.Y, paints.Font, paints.Text);
    }

    private static SKPaint StrokePaint(float width) => new() { Color = SKColors.Black, StrokeWidth = width, IsStroke = true, IsAntialias = true };

    private static SKPaint FillPaint() => new() { Color = SKColors.Black, IsStroke = false, IsAntialias = true };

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
    /// The paints, font and scratch path of one <see cref="DrawBase"/> call, shared by all its items
    /// instead of allocated per item (measured ~11% of a 10k-item frame). Created per call, never
    /// cached across calls, so the renderer stays stateless and safe to use from several threads.
    /// </summary>
    private sealed class BasePaints(RenderOptions options) : IDisposable
    {
        public SKPaint SymbolStroke { get; } = StrokePaint(options.SymbolStrokeWidth);

        public SKPaint WireStroke { get; } = StrokePaint(options.WireStrokeWidth);

        public SKPaint Fill { get; } = FillPaint();

        public SKPaint Text { get; } = new() { Color = SKColors.Black, IsAntialias = true };

        public SKFont Font { get; } = new();

        public SKPath Path { get; } = new();

        public void Dispose()
        {
            SymbolStroke.Dispose();
            WireStroke.Dispose();
            Fill.Dispose();
            Text.Dispose();
            Font.Dispose();
            Path.Dispose();
        }
    }
}
