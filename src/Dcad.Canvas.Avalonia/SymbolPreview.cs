// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Dcad.Core.Library;

namespace Dcad.Canvas.Avalonia;

/// <summary>A library symbol drawn fitted to the control (previews of the selection dialogs and the Library Manager, D-71).
/// Lines only, in the text colour.</summary>
public sealed class SymbolPreview : Control
{
    private const double ArcStepDeg = 10;
    private const double DefaultInset = 8;

    public static readonly StyledProperty<SymbolDef?> SymbolProperty = AvaloniaProperty.Register<SymbolPreview, SymbolDef?>(nameof(Symbol));

    /// <summary>The empty margin kept around the drawing; a thumbnail of a list row needs a small one.</summary>
    public static readonly StyledProperty<double> InsetProperty = AvaloniaProperty.Register<SymbolPreview, double>(nameof(Inset), DefaultInset);

    static SymbolPreview() => AffectsRender<SymbolPreview>(SymbolProperty, InsetProperty);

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

        var lines = symbol.Graphics.SelectMany(Segments).ToList();
        if (lines.Count == 0)
        {
            return;
        }

        var points = lines.SelectMany(l => new[] { l.From, l.To }).ToList();
        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);
        var inset = Inset;
        if (FitScale(Bounds.Size, maxX - minX, maxY - minY, inset) is not { } scale)
        {
            return;
        }

        // Centred in the room left inside the inset.
        var left = inset + ((Bounds.Width - (2 * inset) - ((maxX - minX) * scale)) / 2);
        var top = inset + ((Bounds.Height - (2 * inset) - ((maxY - minY) * scale)) / 2);
        Point Place(Point p) => new(left + ((p.X - minX) * scale), top + ((maxY - p.Y) * scale));
        var pen = new Pen(TextElement.GetForeground(this) ?? Brushes.Black, 1.5);
        foreach (var (from, to) in lines)
        {
            context.DrawLine(pen, Place(from), Place(to));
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
