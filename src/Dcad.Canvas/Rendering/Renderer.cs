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

        foreach (var item in scene.Index.Query(VisibleWorldRect(viewport)))
        {
            DrawItem(canvas, viewport, item, opts);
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
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(state);

        if (state.ToolPreview is { Count: > 0 } preview)
        {
            using var previewPaint = new SKPaint
            {
                Color = SKColors.DarkGreen,
                StrokeWidth = 1.5f,
                IsStroke = true,
                IsAntialias = true,
                PathEffect = SKPathEffect.CreateDash([4f, 4f], 0),
            };

            if (preview.Count == 2)
            {
                var p1 = viewport.WorldToScreen(preview[0]);
                var p2 = viewport.WorldToScreen(preview[1]);
                canvas.DrawRect(SkRectFromCorners(p1, p2), previewPaint);
            }
            else
            {
                DrawPolyline(canvas, preview.Select(viewport.WorldToScreen), closed: false, previewPaint);
            }
        }

        if (state.Snap is { } snap)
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
                    DrawPolyline(
                        canvas,
                        [
                            new Point2(screen.X - size, screen.Y + size),
                            new Point2(screen.X + size, screen.Y + size),
                            new Point2(screen.X, screen.Y - size),
                        ],
                        closed: true,
                        snapPaint);
                    break;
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

    private static void DrawItem(SKCanvas canvas, Viewport viewport, RenderItem item, RenderOptions options)
    {
        switch (item)
        {
            case LineRenderItem line:
                {
                    using var paint = StrokePaint(options.SymbolStrokeWidth);
                    canvas.DrawLine(ToSk(viewport.WorldToScreen(line.From)), ToSk(viewport.WorldToScreen(line.To)), paint);
                    break;
                }

            case PolylineRenderItem polyline:
                {
                    using var paint = StrokePaint(options.SymbolStrokeWidth);
                    DrawPolyline(canvas, polyline.Points.Select(viewport.WorldToScreen), polyline.Closed, paint);
                    break;
                }

            case ArcRenderItem arc:
                {
                    using var paint = StrokePaint(options.SymbolStrokeWidth);
                    DrawArc(canvas, viewport.WorldToScreen, arc.Center, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg, paint);
                    break;
                }

            case CircleRenderItem circle:
                {
                    using var paint = StrokePaint(options.SymbolStrokeWidth);
                    canvas.DrawCircle(ToSk(viewport.WorldToScreen(circle.Center)), (float)(circle.Radius * viewport.Zoom), paint);
                    break;
                }

            case RectRenderItem rect:
                {
                    using var paint = StrokePaint(options.SymbolStrokeWidth);
                    canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(rect.Corner1), viewport.WorldToScreen(rect.Corner2)), paint);
                    break;
                }

            case TextRenderItem text:
                DrawTextIfVisible(canvas, viewport, text.Position, text.Text, text.HeightMm, options);
                break;
            case LabelRenderItem label:
                DrawTextIfVisible(canvas, viewport, label.Position, label.Text, 2.5, options);
                break;
            case SymbolRefRenderItem symbolRef:
                DrawSymbol(canvas, viewport, symbolRef, options);
                break;
            case PinMarkerRenderItem pin:
                {
                    using var paint = FillPaint();
                    canvas.DrawCircle(ToSk(viewport.WorldToScreen(pin.Position)), options.PinMarkerRadius, paint);
                    break;
                }

            case WireRenderItem wire:
                {
                    using var paint = StrokePaint(options.WireStrokeWidth);
                    DrawPolyline(canvas, wire.Points.Select(viewport.WorldToScreen), closed: false, paint);
                    break;
                }

            case OffSheetMarkerRenderItem offSheet:
                {
                    using var paint = StrokePaint(options.WireStrokeWidth);
                    DrawOffSheetMarker(canvas, viewport, offSheet, paint);
                    break;
                }

            default:
                throw new NotSupportedException($"Unknown render item type: {item.GetType()}");
        }
    }

    private static void DrawSymbol(SKCanvas canvas, Viewport viewport, SymbolRefRenderItem symbolRef, RenderOptions options)
    {
        var screenHeight = Math.Abs(symbolRef.Bounds.Height) * viewport.Zoom;
        if (screenHeight < options.MinSymbolDetailPixelHeight)
        {
            using var box = StrokePaint(options.SymbolStrokeWidth);
            var a = viewport.WorldToScreen(new Point2(symbolRef.Bounds.MinX, symbolRef.Bounds.MinY));
            var b = viewport.WorldToScreen(new Point2(symbolRef.Bounds.MaxX, symbolRef.Bounds.MaxY));
            canvas.DrawRect(SkRectFromCorners(a, b), box);
            return;
        }

        Point2 ToWorld(Point2 local)
        {
            var p = symbolRef.Mirrored ? new Point2(-local.X, local.Y) : local;
            p = p.Rotate(symbolRef.Rotation);
            return p + symbolRef.Position;
        }

        using var paint = StrokePaint(options.SymbolStrokeWidth);
        foreach (var primitive in symbolRef.Symbol.Graphics)
        {
            DrawPrimitive(canvas, viewport, ToWorld, primitive, paint, options);
        }
    }

    private static void DrawPrimitive(SKCanvas canvas, Viewport viewport, Func<Point2, Point2> toWorld, Primitive primitive, SKPaint paint, RenderOptions options)
    {
        switch (primitive)
        {
            case LinePrimitive line:
                canvas.DrawLine(ToSk(viewport.WorldToScreen(toWorld(line.From))), ToSk(viewport.WorldToScreen(toWorld(line.To))), paint);
                break;
            case PolylinePrimitive polyline:
                DrawPolyline(canvas, polyline.Points.Select(p => viewport.WorldToScreen(toWorld(p))), polyline.Closed, paint);
                break;
            case ArcPrimitive arc:
                DrawArc(canvas, p => viewport.WorldToScreen(toWorld(p)), arc.Center, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg, paint);
                break;
            case CirclePrimitive circle:
                canvas.DrawCircle(ToSk(viewport.WorldToScreen(toWorld(circle.Center))), (float)(circle.Radius * viewport.Zoom), paint);
                break;
            case RectanglePrimitive rect:
                canvas.DrawRect(SkRectFromCorners(viewport.WorldToScreen(toWorld(rect.Corner1)), viewport.WorldToScreen(toWorld(rect.Corner2))), paint);
                break;
            case TextPrimitive text:
                DrawTextIfVisible(canvas, viewport, toWorld(text.Position), text.Text, text.HeightMm, options);
                break;
            default:
                throw new NotSupportedException($"Unknown primitive type: {primitive.GetType()}");
        }
    }

    /// <summary>Samples the arc in the space before <paramref name="toScreen"/>, so any mirror/rotation/viewport transform is handled uniformly (no angle-sign special-casing).</summary>
    private static void DrawArc(SKCanvas canvas, Func<Point2, Point2> toScreen, Point2 center, double radius, double startAngleDeg, double sweepAngleDeg, SKPaint paint)
    {
        const int segments = 32;
        var points = new SKPoint[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            var t = startAngleDeg + sweepAngleDeg * i / segments;
            var rad = t * Math.PI / 180;
            var local = new Point2(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
            points[i] = ToSk(toScreen(local));
        }

        using var path = new SKPath();
        path.AddPoly(points, close: false);
        canvas.DrawPath(path, paint);
    }

    private static void DrawPolyline(SKCanvas canvas, IEnumerable<Point2> points, bool closed, SKPaint paint)
    {
        using var path = new SKPath();
        path.AddPoly(points.Select(ToSk).ToArray(), close: closed);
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

    private static void DrawTextIfVisible(SKCanvas canvas, Viewport viewport, Point2 position, string text, double heightMm, RenderOptions options)
    {
        var screenHeight = (float)(heightMm * viewport.Zoom);
        if (screenHeight < options.MinTextPixelHeight || text.Length == 0)
        {
            return;
        }

        using var font = new SKFont { Size = screenHeight };
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        var p = viewport.WorldToScreen(position);
        canvas.DrawText(text, (float)p.X, (float)p.Y, font, paint);
    }

    private static SKPaint StrokePaint(float width) => new() { Color = SKColors.Black, StrokeWidth = width, IsStroke = true, IsAntialias = true };

    private static SKPaint FillPaint() => new() { Color = SKColors.Black, IsStroke = false, IsAntialias = true };

    private static SKPoint ToSk(Point2 p) => new((float)p.X, (float)p.Y);

    private static SKRect SkRectFromCorners(Point2 a, Point2 b) =>
        SKRect.Create((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y), (float)Math.Abs(b.X - a.X), (float)Math.Abs(b.Y - a.Y));
}
