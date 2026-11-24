// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Frames;

/// <summary>
/// CR-35: what the painters of one page's frame elements share - the canvas, the view, the text the expressions make
/// (<see cref="Content"/>) and the paints and fonts, created once and disposed together. An element is laid out in millimetres from
/// the lower left corner of what holds it, y up, like the page; <see cref="ToScreen"/> maps that onto the canvas.
/// </summary>
public sealed class FramePaintContext : IDisposable
{
    private readonly RenderOptions _options;
    private readonly Dictionary<(PenRole, double), SKPaint> _pens = [];
    private readonly Dictionary<PenRole, SKPaint> _texts = [];
    private readonly Dictionary<float, SKFont> _fonts = [];
    private SKPaint? _paper;

    public FramePaintContext(SKCanvas canvas, Viewport viewport, RenderOptions options, FrameContent content, bool showText)
    {
        Canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        Viewport = viewport;
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Content = content ?? throw new ArgumentNullException(nameof(content));
        ShowText = showText;
    }

    public SKCanvas Canvas { get; }

    public Viewport Viewport { get; }

    public FrameContent Content { get; }

    /// <summary>False when the view is too small for text to be legible; a frame then draws its lines only.</summary>
    public bool ShowText { get; }

    public SKPaint Paper => _paper ??= new SKPaint { Color = _options.Style.Paper, Style = SKPaintStyle.Fill };

    private SKColor Colour(PenRole role) => role switch
    {
        PenRole.Light => _options.Style.ZoneLine,
        PenRole.Text => _options.Style.Text,
        PenRole.Caption => _options.Style.Caption,
        _ => _options.Style.Frame,
    };

    /// <summary>The paint of a line: its role's colour, <see cref="FramePen.WidthMm"/> at the current zoom, never thinner than a pixel.</summary>
    public SKPaint Stroke(FramePen pen)
    {
        ArgumentNullException.ThrowIfNull(pen);
        if (!_pens.TryGetValue((pen.Role, pen.WidthMm), out var paint))
        {
            paint = new SKPaint
            {
                Color = Colour(pen.Role),
                StrokeWidth = (float)Math.Max(pen.WidthMm * Viewport.Zoom, _options.MinStrokePixels),
                IsStroke = true,
                IsAntialias = true,
            };
            _pens[(pen.Role, pen.WidthMm)] = paint;
        }

        return paint;
    }

    /// <summary>The paint of a text in the colour of <paramref name="role"/>.</summary>
    public SKPaint TextPaint(PenRole role)
    {
        if (!_texts.TryGetValue(role, out var paint))
        {
            paint = new SKPaint { Color = Colour(role), IsAntialias = true };
            _texts[role] = paint;
        }

        return paint;
    }

    /// <summary>A font of <paramref name="sizeMm"/> at the current zoom, never smaller than a pixel.</summary>
    public SKFont Font(double sizeMm)
    {
        var pixels = Math.Max(1.0f, (float)(sizeMm * Viewport.Zoom));
        if (!_fonts.TryGetValue(pixels, out var font))
        {
            font = new SKFont(DrawingFonts.Regular, pixels);
            _fonts[pixels] = font;
        }

        return font;
    }

    /// <summary>The screen position of the point (<paramref name="x"/>, <paramref name="y"/>) of what has its lower left corner at <paramref name="origin"/>.</summary>
    public Point2 ToScreen(Point2 origin, double x, double y) => Viewport.WorldToScreen(new Point2(origin.X + x, origin.Y + y));

    public void Dispose()
    {
        _paper?.Dispose();
        foreach (var paint in _pens.Values)
        {
            paint.Dispose();
        }

        foreach (var paint in _texts.Values)
        {
            paint.Dispose();
        }

        foreach (var font in _fonts.Values)
        {
            font.Dispose();
        }

        _pens.Clear();
        _texts.Clear();
        _fonts.Clear();
    }
}
