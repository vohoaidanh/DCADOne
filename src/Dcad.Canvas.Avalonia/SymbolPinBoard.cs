// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// A symbol with a control at each of its pins (CR-55): what stands for a pin is typed where the pin is, not in a list beside the
/// picture. Each child names its pin by <see cref="PinProperty"/>; it stands past the pin's end, on the side the pin points to. Children on
/// one side never cover each other; one whose pin the symbol does not draw stands in a row underneath.
/// </summary>
public sealed class SymbolPinBoard : Panel
{
    /// <summary>The scale a drawing has when nothing asks for more or less (pixels per millimetre).</summary>
    private const double UsualScale = 6;

    /// <summary>The height a drawing keeps to while its rows of pins do not ask for more.</summary>
    private const double UsualHeight = 72;

    private const double Gap = 5;
    private const double UsualWidth = 400;

    public static readonly StyledProperty<SymbolDef?> SymbolProperty = AvaloniaProperty.Register<SymbolPinBoard, SymbolDef?>(nameof(Symbol));

    /// <summary>The pin a child stands at.</summary>
    public static readonly AttachedProperty<string?> PinProperty = AvaloniaProperty.RegisterAttached<SymbolPinBoard, Control, string?>("Pin");

    static SymbolPinBoard()
    {
        AffectsMeasure<SymbolPinBoard>(SymbolProperty);
        AffectsParentMeasure<SymbolPinBoard>(PinProperty);
    }

    private readonly Picture _picture;

    public SymbolPinBoard()
    {
        _picture = new Picture(this);
        VisualChildren.Add(_picture); // a panel cannot draw by itself; the picture is no child of the items
    }

    public SymbolDef? Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    public static string? GetPin(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(PinProperty);
    }

    public static void SetPin(Control control, string? value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(PinProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(Size.Infinity);
        }

        _picture.Measure(Size.Infinity);
        return Plan(double.IsInfinity(availableSize.Width) ? UsualWidth : availableSize.Width).Size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (child, place) in Plan(finalSize.Width).Places)
        {
            child.Arrange(place);
        }

        _picture.Arrange(new Rect(finalSize));
        _picture.InvalidateVisual();
        return finalSize;
    }

    /// <summary>The symbol itself, under the children.</summary>
    private sealed class Picture : Control
    {
        private readonly SymbolPinBoard _board;

        static Picture() => AffectsRender<Picture>(TextElement.ForegroundProperty);

        public Picture(SymbolPinBoard board)
        {
            _board = board;
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (_board.Symbol is not { } symbol)
            {
                return;
            }

            var plan = _board.Plan(Bounds.Width);
            var pen = new Pen(TextElement.GetForeground(this) ?? Brushes.Black, 1.5);
            foreach (var (from, to) in SymbolPreview.LinesOf(symbol))
            {
                context.DrawLine(pen, plan.At(from), plan.At(to));
            }
        }
    }

    private sealed record Layout(Size Size, double Scale, Point Origin, IReadOnlyList<(Control Child, Rect Place)> Places)
    {
        /// <summary>Millimetres, Y up, to the board.</summary>
        public Point At(Point p) => new(Origin.X + (p.X * Scale), Origin.Y - (p.Y * Scale));
    }

    private Layout Plan(double width)
    {
        var anchors = Symbol?.PinAnchors.DistinctBy(p => p.Pin.Pin).ToDictionary(p => p.Pin.Pin, StringComparer.Ordinal) ?? [];
        var at = Children.Select(c => (Child: c, Anchor: GetPin(c) is { } pin ? anchors.GetValueOrDefault(pin) : null)).ToList();
        List<(Control Child, SymbolPinAnchor Anchor)> On(Direction side) =>
            [.. at.Where(x => x.Anchor?.Outward == side).Select(x => (x.Child, x.Anchor!))
                .OrderBy(x => side is Direction.Left or Direction.Right ? -x.Item2.Position.Y : x.Item2.Position.X)];
        var (left, right, up, down) = (On(Direction.Left), On(Direction.Right), On(Direction.Up), On(Direction.Down));
        static double Widest(List<(Control Child, SymbolPinAnchor Anchor)> side) => side.Count == 0 ? 0 : side.Max(x => x.Child.DesiredSize.Width) + Gap;
        static double Highest(List<(Control Child, SymbolPinAnchor Anchor)> side) => side.Count == 0 ? 0 : side.Max(x => x.Child.DesiredSize.Height) + Gap;

        var points = Symbol is { } symbol
            ? [.. SymbolPreview.LinesOf(symbol).SelectMany(l => new[] { l.From, l.To }), .. symbol.PinAnchors.Select(p => new Point(p.Position.X, p.Position.Y))]
            : new List<Point>();
        if (points.Count == 0)
        {
            points.Add(default);
        }

        var (minX, maxX, minY, maxY) = (points.Min(p => p.X), points.Max(p => p.X), points.Min(p => p.Y), points.Max(p => p.Y));

        // Large enough that neighbours on a side have room, small enough for the width there is.
        var room = Math.Max(20, width - Widest(left) - Widest(right));
        var rows = Math.Max(Needed(left), Needed(right));
        var scale = Math.Min(Math.Max(rows, Math.Min(UsualScale, UsualHeight / Math.Max(1, maxY - minY))), room / Math.Max(1, maxX - minX));

        var half = 2.0;
        foreach (var side in new[] { left, right })
        {
            half = Math.Max(half, side.Count == 0 ? 0 : side.Max(x => x.Child.DesiredSize.Height) / 2);
        }

        var (above, below) = (Math.Max(Highest(up), half), Math.Max(Highest(down), half));
        var height = above + ((maxY - minY) * scale) + below;
        var origin = new Point(
            Widest(left) + ((room - ((maxX - minX) * scale)) / 2) - (minX * scale),
            above + (maxY * scale));
        Point At(SymbolPinAnchor pin) => new(origin.X + (pin.Position.X * scale), origin.Y - (pin.Position.Y * scale));

        var places = new List<(Control, Rect)>();
        Along(left, p => p.Y, s => s.Height, (p, s, c) => new Rect(new Point(p.X - Gap - s.Width, c - (s.Height / 2)), s));
        Along(right, p => p.Y, s => s.Height, (p, s, c) => new Rect(new Point(p.X + Gap, c - (s.Height / 2)), s));
        Along(up, p => p.X, s => s.Width, (p, s, c) => new Rect(new Point(c - (s.Width / 2), p.Y - Gap - s.Height), s));
        Along(down, p => p.X, s => s.Width, (p, s, c) => new Rect(new Point(c - (s.Width / 2), p.Y + Gap), s));

        var x = 0.0;
        var rest = at.Where(p => p.Anchor is null).Select(p => p.Child).ToList();
        foreach (var child in rest)
        {
            places.Add((child, new Rect(new Point(x, height + Gap), child.DesiredSize)));
            x += child.DesiredSize.Width + Gap;
        }

        height = Math.Max(height, places.Select(p => p.Item2.Bottom).DefaultIfEmpty(0).Max());
        return new Layout(new Size(width, height), scale, origin, places);

        // Each child at its pin; those that would lie on each other are spread, evenly to both sides.
        void Along(List<(Control Child, SymbolPinAnchor Anchor)> side, Func<Point, double> axis, Func<Size, double> length, Func<Point, Size, double, Rect> place)
        {
            var centres = new double[side.Count];
            var end = double.NegativeInfinity;
            for (var i = 0; i < side.Count; i++)
            {
                var size = length(side[i].Child.DesiredSize);
                centres[i] = Math.Max(axis(At(side[i].Anchor)), end + (size / 2));
                end = centres[i] + (size / 2) + 2;
            }

            var moved = side.Count == 0 ? 0 : centres.Select((c, i) => c - axis(At(side[i].Anchor))).Average();
            for (var i = 0; i < side.Count; i++)
            {
                places.Add((side[i].Child, place(At(side[i].Anchor), side[i].Child.DesiredSize, centres[i] - moved)));
            }
        }

        // The scale at which the children of a left or right side stand one under the other.
        static double Needed(List<(Control Child, SymbolPinAnchor Anchor)> side)
        {
            var needed = 0.0;
            for (var i = 1; i < side.Count; i++)
            {
                if (Math.Abs(side[i - 1].Anchor.Position.Y - side[i].Anchor.Position.Y) is > 0.1 and var apart)
                {
                    needed = Math.Max(needed, (side[i].Child.DesiredSize.Height + 3) / apart);
                }
            }

            return needed;
        }
    }
}
