// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Canvas.Avalonia;

/// <summary>A library symbol drawn fitted to the control (previews of the selection dialogs and the Library Manager, D-71).
/// Lines only, in the text colour; <see cref="IsDetailed"/> adds the page's grid, the texts and the pins with their names (CR-39).</summary>
public sealed class SymbolPreview : Control
{
    private const double ArcStepDeg = 10;
    private const double DefaultInset = 8;

    public static readonly StyledProperty<SymbolDef?> SymbolProperty = AvaloniaProperty.Register<SymbolPreview, SymbolDef?>(nameof(Symbol));

    /// <summary>The empty margin kept around the drawing; a thumbnail of a list row needs a small one.</summary>
    public static readonly StyledProperty<double> InsetProperty = AvaloniaProperty.Register<SymbolPreview, double>(nameof(Inset), DefaultInset);

    /// <summary>CR-39: draws the grid, the symbol's texts and its pins with their names too - the big preview, not a thumbnail.</summary>
    public static readonly StyledProperty<bool> IsDetailedProperty = AvaloniaProperty.Register<SymbolPreview, bool>(nameof(IsDetailed));

    /// <summary>The turn the symbol is shown with.</summary>
    public static readonly StyledProperty<Rotation> RotationProperty = AvaloniaProperty.Register<SymbolPreview, Rotation>(nameof(Rotation));

    /// <summary>The most a detailed preview enlarges (pixels per millimetre), so a lamp is not drawn as big as an I/O block.</summary>
    private const double DetailMaxScale = 12;

    private const double GridMm = 2.5;
    private const double PinRadiusMm = 0.5;
    private const double PinTextMm = 1.8;

    /// <summary>The ink is the inherited foreground: drawn again when the theme changes.</summary>
    static SymbolPreview() => AffectsRender<SymbolPreview>(SymbolProperty, InsetProperty, IsDetailedProperty, RotationProperty, TextElement.ForegroundProperty);

    public bool IsDetailed
    {
        get => GetValue(IsDetailedProperty);
        set => SetValue(IsDetailedProperty, value);
    }

    public Rotation Rotation
    {
        get => GetValue(RotationProperty);
        set => SetValue(RotationProperty, value);
    }

    public double Inset
    {
        get => GetValue(InsetProperty);
        set => SetValue(InsetProperty, value);
    }

    public SymbolDef? Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        if (Symbol is not { } symbol)
        {
            return;
        }

        Point Turn(Point p)
        {
            var turned = new Point2(p.X, p.Y).Rotate(Rotation);
            return new Point(turned.X, turned.Y);
        }

        var lines = symbol.Graphics.SelectMany(Segments).Select(l => (From: Turn(l.From), To: Turn(l.To))).ToList();
        if (lines.Count == 0)
        {
            return;
        }

        var points = lines.SelectMany(l => new[] { l.From, l.To }).ToList();
        if (IsDetailed)
        {
            points.AddRange(symbol.PinAnchors.Select(p => Turn(new Point(p.Position.X, p.Position.Y))));
        }

        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);
        var inset = Inset;
        if (FitScale(Bounds.Size, maxX - minX, maxY - minY, inset) is not { } fit)
        {
            return;
        }

        var scale = fit;
        var names = default(Thickness);
        if (IsDetailed)
        {
            // The pin names stand outside the drawing: room for them first, measured at the larger scale they could have.
            scale = Math.Min(fit, DetailMaxScale);
            names = PinNameRoom(symbol, TextElement.GetForeground(this) ?? Brushes.Black, scale);
            if (FitScale(Bounds.Size.Deflate(names), maxX - minX, maxY - minY, inset) is { } smaller)
            {
                scale = Math.Min(smaller, scale);
            }
            else
            {
                names = default; // no room for them at all: the drawing itself comes first
            }
        }

        // Centred in the room left inside the inset.
        var left = inset + names.Left + ((Bounds.Width - names.Left - names.Right - (2 * inset) - ((maxX - minX) * scale)) / 2);
        var top = inset + names.Top + ((Bounds.Height - names.Top - names.Bottom - (2 * inset) - ((maxY - minY) * scale)) / 2);
        Point Place(Point p) => new(left + ((p.X - minX) * scale), top + ((maxY - p.Y) * scale));
        var ink = TextElement.GetForeground(this) ?? Brushes.Black;
        if (IsDetailed)
        {
            DrawGrid(context, ink, Place(default), GridMm * scale);
        }

        var pen = new Pen(ink, 1.5);
        foreach (var (from, to) in lines)
        {
            context.DrawLine(pen, Place(from), Place(to));
        }

        if (IsDetailed)
        {
            DrawDetails(context, symbol, ink, p => Place(Turn(new Point(p.X, p.Y))), scale);
        }
    }

    /// <summary>The page's grid as faint dots, through the symbol's own origin.</summary>
    private void DrawGrid(DrawingContext context, IBrush ink, Point origin, double step)
    {
        if (step < 4)
        {
            return;
        }

        using (context.PushOpacity(0.18))
        {
            for (var x = ((origin.X % step) + step) % step; x < Bounds.Width; x += step)
            {
                for (var y = ((origin.Y % step) + step) % step; y < Bounds.Height; y += step)
                {
                    context.FillRectangle(ink, new Rect(x - 0.5, y - 0.5, 1, 1));
                }
            }
        }
    }

    /// <summary>The symbol's texts, and each pin: a ring where a wire lands and its name past it.</summary>
    private void DrawDetails(DrawingContext context, SymbolDef symbol, IBrush ink, Func<Point2, Point> place, double scale)
    {
        foreach (var text in symbol.Graphics.OfType<TextPrimitive>())
        {
            var along = text.HAlign switch { HorizontalAlign.Left => 0, HorizontalAlign.Right => 1, _ => 0.5 };
            var down = text.VAlign switch { VerticalAlign.Top => 0, VerticalAlign.Middle => 0.5, _ => 1.0 };
            DrawText(context, text.Text, ink, text.HeightMm * scale, place(text.Position), along, down, Upright(text.Rotation.Add(Rotation)));
        }

        var ring = new Pen(ink, 1.2);
        foreach (var pin in symbol.PinAnchors)
        {
            var at = place(pin.Position);
            var outward = Outward(pin.Outward).Rotate(Rotation);
            context.DrawEllipse(null, ring, at, PinRadiusMm * scale, PinRadiusMm * scale);

            // Past the ring, where nothing of the symbol is drawn, along the pin (an upright one is read from the right).
            var upright = Math.Abs(outward.Y) > Math.Abs(outward.X);
            var gap = PinGap(scale);
            var start = new Point(at.X + (outward.X * gap), at.Y - (outward.Y * gap));
            DrawText(context, pin.Pin.Pin, ink, PinTextMm * scale, start, (upright ? outward.Y : outward.X) > 0 ? 0 : 1, 0.5, upright);
        }
    }

    /// <summary>The room the pin names take past the drawing on each side.</summary>
    private Thickness PinNameRoom(SymbolDef symbol, IBrush ink, double scale)
    {
        double left = 0, top = 0, right = 0, bottom = 0;
        foreach (var pin in symbol.PinAnchors)
        {
            var outward = Outward(pin.Outward).Rotate(Rotation);
            var length = PinGap(scale) + Format(pin.Pin.Pin, ink, PinTextMm * scale).Width;
            if (Math.Abs(outward.Y) > Math.Abs(outward.X))
            {
                (top, bottom) = outward.Y > 0 ? (Math.Max(top, length), bottom) : (top, Math.Max(bottom, length));
            }
            else
            {
                (left, right) = outward.X > 0 ? (left, Math.Max(right, length)) : (Math.Max(left, length), right);
            }
        }

        return new Thickness(left, top, right, bottom);
    }

    private static double PinGap(double scale) => (PinRadiusMm * scale) + 4;

    private static Point2 Outward(Direction direction) => direction switch
    {
        Direction.Left => new(-1, 0),
        Direction.Right => new(1, 0),
        Direction.Up => new(0, 1),
        _ => new(0, -1),
    };

    private static bool Upright(Rotation rotation) => rotation is Rotation.R90 or Rotation.R270;

    private FormattedText Format(string text, IBrush ink, double height) => new(
        text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this)), Math.Clamp(height * 1.3, 8, 16), ink);

    /// <summary>A text with the point <paramref name="along"/> / <paramref name="down"/> of its box (0…1) at <paramref name="at"/>, level or
    /// read from the right.</summary>
    private void DrawText(DrawingContext context, string text, IBrush ink, double height, Point at, double along, double down, bool upright)
    {
        var formatted = Format(text, ink, height);
        var turn = upright ? Matrix.CreateRotation(-Math.PI / 2) : Matrix.Identity;
        using (context.PushTransform(turn * Matrix.CreateTranslation(at.X, at.Y)))
        {
            context.DrawText(formatted, new Point(-formatted.Width * along, -formatted.Height * down));
        }
    }

    /// <summary>How much a drawing of this span is scaled to fit inside the padding; null when the control has no room for it.</summary>
    public static double? FitScale(Size size, double spanX, double spanY) => FitScale(size, spanX, spanY, DefaultInset);

    /// <summary>As <see cref="FitScale(Size, double, double)"/>, inside an inset of <paramref name="inset"/>.</summary>
    public static double? FitScale(Size size, double spanX, double spanY, double inset)
    {
        var (width, height) = (size.Width - (2 * inset), size.Height - (2 * inset));
        return width > 0 && height > 0 ? Math.Min(width / Math.Max(spanX, 1), height / Math.Max(spanY, 1)) : null;
    }

    /// <summary>What a symbol draws, as straight pieces in its own millimetres.</summary>
    internal static IEnumerable<(Point From, Point To)> LinesOf(SymbolDef symbol) => symbol.Graphics.SelectMany(Segments);

    private static IEnumerable<(Point From, Point To)> Segments(Primitive primitive) => primitive switch
    {
        LinePrimitive l => [(new Point(l.From.X, l.From.Y), new Point(l.To.X, l.To.Y))],
        PolylinePrimitive p => Chain(p.Points.Select(x => new Point(x.X, x.Y)).ToList(), p.Closed),
        RectanglePrimitive r => Chain(
            [new(r.Corner1.X, r.Corner1.Y), new(r.Corner2.X, r.Corner1.Y), new(r.Corner2.X, r.Corner2.Y), new(r.Corner1.X, r.Corner2.Y)],
            closed: true),
        CirclePrimitive c => Arc(c.Center.X, c.Center.Y, c.Radius, 0, 360),
        ArcPrimitive a => Arc(a.Center.X, a.Center.Y, a.Radius, a.StartAngleDeg, a.SweepAngleDeg),
        _ => [],
    };

    private static IEnumerable<(Point From, Point To)> Chain(List<Point> points, bool closed)
    {
        for (var i = 0; i + 1 < points.Count; i++)
        {
            yield return (points[i], points[i + 1]);
        }

        if (closed && points.Count > 2)
        {
            yield return (points[^1], points[0]);
        }
    }

    private static IEnumerable<(Point From, Point To)> Arc(double x, double y, double radius, double start, double sweep)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / ArcStepDeg));
        Point At(int i)
        {
            var angle = (start + (sweep * i / steps)) * Math.PI / 180;
            return new Point(x + (radius * Math.Cos(angle)), y + (radius * Math.Sin(angle)));
        }

        for (var i = 0; i < steps; i++)
        {
            yield return (At(i), At(i + 1));
        }
    }
}
