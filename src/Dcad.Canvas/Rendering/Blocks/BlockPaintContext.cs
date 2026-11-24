// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>
/// CR-34: what the painters of one page's blocks share - the canvas, the view, the text a block's expressions make
/// (<see cref="Content"/>) and the paints and fonts, created once and disposed together. A block is laid out in its own
/// millimetres from its top left corner (y down); <see cref="ToScreen"/> maps that onto the canvas.
/// </summary>
public sealed class BlockPaintContext : IDisposable
{
    private readonly RenderOptions _options;
    private readonly Dictionary<BlockLineWeight, SKPaint> _lines = [];
    private readonly Dictionary<float, SKFont> _fonts = [];
    private SKPaint? _paper;
    private SKPaint? _text;
    private SKPaint? _caption;

    public BlockPaintContext(SKCanvas canvas, Viewport viewport, RenderOptions options, BlockContent content, bool showText)
    {
        Canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        Viewport = viewport;
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Content = content ?? throw new ArgumentNullException(nameof(content));
        ShowText = showText;
    }

    public SKCanvas Canvas { get; }

    public Viewport Viewport { get; }

    public BlockContent Content { get; }

    /// <summary>False when the view is too small for text to be legible; blocks then draw their lines only.</summary>
    public bool ShowText { get; }

    public SKPaint Paper => _paper ??= new SKPaint { Color = _options.Style.Paper, Style = SKPaintStyle.Fill };

    public SKPaint TextPaint => _text ??= new SKPaint { Color = _options.Style.Text, IsAntialias = true };

    public SKPaint CaptionPaint => _caption ??= new SKPaint { Color = _options.Style.Caption, IsAntialias = true };

    /// <summary>The paint of a line of the given weight: heavy and medium lines in the frame colour, thin ones in the zone line colour.</summary>
    public SKPaint Line(BlockLineWeight weight)
    {
        if (!_lines.TryGetValue(weight, out var paint))
        {
            var (colour, widthMm) = weight switch
            {
                BlockLineWeight.Heavy => (_options.Style.Frame, 0.50),
                BlockLineWeight.Medium => (_options.Style.Frame, 0.35),
                _ => (_options.Style.ZoneLine, 0.25),
            };
            paint = new SKPaint
            {
                Color = colour,
                StrokeWidth = (float)Math.Max(widthMm * Viewport.Zoom, _options.MinStrokePixels),
                IsStroke = true,
                IsAntialias = true,
            };
            _lines[weight] = paint;
        }

        return paint;
    }

    /// <summary>A font of <paramref name="sizeMm"/> at the current zoom, never smaller than <paramref name="minPixels"/>.</summary>
    public SKFont Font(double sizeMm, float minPixels = 1.0f)
    {
        var pixels = Math.Max(minPixels, (float)(sizeMm * Viewport.Zoom));
        if (!_fonts.TryGetValue(pixels, out var font))
        {
            font = new SKFont(DrawingFonts.Regular, pixels);
            _fonts[pixels] = font;
        }

        return font;
    }

    /// <summary>The screen position of the point (<paramref name="x"/>, <paramref name="y"/>) of a block placed at <paramref name="bounds"/>.</summary>
    public Point2 ToScreen(Rect2 bounds, double x, double y) => Viewport.WorldToScreen(new Point2(bounds.MinX + x, bounds.MaxY - y));

    public void DrawLine(Rect2 bounds, BlockLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var from = ToScreen(bounds, line.X1, line.Y1);
        var to = ToScreen(bounds, line.X2, line.Y2);
        Canvas.DrawLine((float)from.X, (float)from.Y, (float)to.X, (float)to.Y, Line(line.Weight));
    }

    /// <summary>Fills (when <paramref name="fill"/>) and outlines the whole block.</summary>
    public void DrawFrame(Rect2 bounds, bool fill, BlockLineWeight weight)
    {
        var a = ToScreen(bounds, 0, 0);
        var b = ToScreen(bounds, bounds.Width, bounds.Height);
        var rect = SKRect.Create((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y), (float)Math.Abs(b.X - a.X), (float)Math.Abs(b.Y - a.Y));
        if (fill)
        {
            Canvas.DrawRect(rect, Paper);
        }

        Canvas.DrawRect(rect, Line(weight));
    }

    public void Dispose()
    {
        _paper?.Dispose();
        _text?.Dispose();
        _caption?.Dispose();
        foreach (var paint in _lines.Values)
        {
            paint.Dispose();
        }

        foreach (var font in _fonts.Values)
        {
            font.Dispose();
        }

        _lines.Clear();
        _fonts.Clear();
    }
}
