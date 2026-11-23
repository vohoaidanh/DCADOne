// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>
/// CR-31: a network drawn as engineers sketch it - the bus line (two lines, H and L, for a pair bus), each member as a box
/// on a stub, and a 120 Ω resistor across the lines where the bus is terminated. Colours from the theme (ink, line, the
/// primary and the orange icon role), so it follows light and dark.
/// </summary>
public sealed class BusDiagram : Control
{
    public static readonly StyledProperty<IReadOnlyList<BusNode>?> NodesProperty =
        AvaloniaProperty.Register<BusDiagram, IReadOnlyList<BusNode>?>(nameof(Nodes));

    public static readonly StyledProperty<bool> IsPairProperty = AvaloniaProperty.Register<BusDiagram, bool>(nameof(IsPair), true);

    static BusDiagram() => AffectsRender<BusDiagram>(NodesProperty, IsPairProperty);

    public IReadOnlyList<BusNode>? Nodes
    {
        get => GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public bool IsPair
    {
        get => GetValue(IsPairProperty);
        set => SetValue(IsPairProperty, value);
    }

    private IBrush Brush(string key, IBrush fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : fallback;

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var nodes = Nodes ?? [];
        var ink = Brush("ShInkBrush", Brushes.Black);
        var muted = Brush("ShInk3Brush", Brushes.Gray);
        var fill = Brush("ShPrimarySoftBrush", Brushes.LightBlue);
        var edge = Brush("ShPrimaryLineBrush", Brushes.SteelBlue);
        var resistor = Brush("ShIconOrangeBrush", Brushes.Orange);
        var line = new Pen(ink, 1.5);
        var width = Bounds.Width;
        const double left = 24, boxW = 84, boxH = 26, top = 8, highY = 64, lowY = 78;
        var right = Math.Max(left + 40, width - 24);
        context.DrawLine(line, new Point(left, highY), new Point(right, highY));
        if (IsPair)
        {
            context.DrawLine(line, new Point(left, lowY), new Point(right, lowY));
            Label(context, "H", left - 14, highY - 8, muted);
            Label(context, "L", left - 14, lowY - 8, muted);
        }

        if (nodes.Count == 0)
        {
            return;
        }

        var step = (right - left) / nodes.Count;
        for (var i = 0; i < nodes.Count; i++)
        {
            var x = left + (step * (i + 0.5));
            var box = new Rect(x - (boxW / 2), top, boxW, boxH);
            context.DrawRectangle(fill, new Pen(edge, 1), box, 3, 3);
            Label(context, nodes[i].Tag, x, top + 5, ink, centred: true);
            context.DrawLine(line, new Point(x - 6, box.Bottom), new Point(x - 6, highY));
            context.FillRectangle(ink, new Rect(x - 8, highY - 2, 4, 4));
            if (IsPair)
            {
                context.DrawLine(line, new Point(x + 6, box.Bottom), new Point(x + 6, lowY));
                context.FillRectangle(ink, new Rect(x + 4, lowY - 2, 4, 4));
            }

            if (nodes[i].Terminated)
            {
                // The terminating resistor across the lines (pair) or below the line, and its value.
                var rx = x + 22;
                var r = IsPair ? new Rect(rx - 4, highY + 1, 8, lowY - highY - 2) : new Rect(rx - 4, highY + 4, 8, 14);
                context.DrawLine(new Pen(resistor, 1.5), new Point(rx, highY), new Point(rx, IsPair ? lowY : highY + 4));
                context.DrawRectangle(Brush("ShSurfaceBrush", Brushes.White), new Pen(resistor, 1.5), r);
                Label(context, "120 Ω", rx + 7, IsPair ? lowY + 4 : highY + 18, resistor);
            }
        }
    }

    private static void Label(DrawingContext context, string text, double x, double y, IBrush brush, bool centred = false)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default), 11, brush);
        context.DrawText(formatted, new Point(centred ? x - (formatted.Width / 2) : x, y));
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 400 : availableSize.Width, 100);
}
