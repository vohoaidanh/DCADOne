// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Frames;

/// <summary>Draws one kind of <see cref="FrameElement"/> (CR-35). Painters do not know each other or the renderer: a new kind of
/// element is a painter added to <see cref="FrameElementPainters.All"/>.</summary>
public interface IFrameElementPainter
{
    bool CanPaint(FrameElement element);

    /// <summary>Draws <paramref name="element"/>; <paramref name="origin"/> is the lower left corner of what holds it, in world mm.</summary>
    void Paint(FramePaintContext context, FrameElement element, Point2 origin);
}

/// <summary>The painters of the frame elements, and the calls that draw a frame's elements and title blocks onto a page.</summary>
public static class FrameElementPainters
{
    public static IReadOnlyList<IFrameElementPainter> All { get; } =
        [new LineElementPainter(), new RectangleElementPainter(), new TextElementPainter(), new PolylineElementPainter(), new CircleElementPainter(), new ArcElementPainter()];

    /// <summary>Draws <paramref name="elements"/> in order. An element no painter knows is skipped, never an error.</summary>
    public static void PaintAll(FramePaintContext context, IEnumerable<FrameElement> elements, Point2 origin)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(elements);
        foreach (var element in elements)
        {
            All.FirstOrDefault(p => p.CanPaint(element))?.Paint(context, element, origin);
        }
    }

    /// <summary>Draws what a plot frame holds above the page format: its own elements, then each title block at its place.</summary>
    public static void PaintFrame(FramePaintContext context, PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(frame);
        PaintAll(context, frame.Elements, Point2.Origin);
        foreach (var placement in frame.TitleBlocks)
        {
            var bounds = frame.BoundsOf(placement);
            if (bounds.Width > 0 && bounds.Height > 0)
            {
                PaintAll(context, placement.Block.Elements, new Point2(bounds.MinX, bounds.MinY));
            }
        }
    }
}

internal sealed class LineElementPainter : IFrameElementPainter
{
    public bool CanPaint(FrameElement element) => element is LineElement;

    public void Paint(FramePaintContext context, FrameElement element, Point2 origin)
    {
        var line = (LineElement)element;
        var from = context.ToScreen(origin, line.X1, line.Y1);
        var to = context.ToScreen(origin, line.X2, line.Y2);
        context.Canvas.DrawLine((float)from.X, (float)from.Y, (float)to.X, (float)to.Y, context.Stroke(line.Pen));
    }
}

internal sealed class RectangleElementPainter : IFrameElementPainter
{
    public bool CanPaint(FrameElement element) => element is RectangleElement;

    public void Paint(FramePaintContext context, FrameElement element, Point2 origin)
    {
        var rectangle = (RectangleElement)element;
        var a = context.ToScreen(origin, rectangle.X, rectangle.Y);
        var b = context.ToScreen(origin, rectangle.X + rectangle.Width, rectangle.Y + rectangle.Height);
        var box = SKRect.Create((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y), (float)Math.Abs(b.X - a.X), (float)Math.Abs(b.Y - a.Y));
        if (rectangle.Filled)
        {
            context.Canvas.DrawRect(box, context.Paper);
        }

        context.Canvas.DrawRect(box, context.Stroke(rectangle.Pen));
    }
}

/// <summary>CR-35 step 6: lines through points, closed (and filled with the paper) when the element says so.</summary>
internal sealed class PolylineElementPainter : IFrameElementPainter
{
    public bool CanPaint(FrameElement element) => element is PolylineElement;

    public void Paint(FramePaintContext context, FrameElement element, Point2 origin)
    {
        var polyline = (PolylineElement)element;
        if (polyline.Points.Count < 2)
        {
            return;
        }

        using var path = new SKPath();
        for (var i = 0; i < polyline.Points.Count; i++)
        {
            var at = context.ToScreen(origin, polyline.Points[i].X, polyline.Points[i].Y);
            if (i == 0)
            {
                path.MoveTo((float)at.X, (float)at.Y);
            }
            else
            {
                path.LineTo((float)at.X, (float)at.Y);
            }
        }

        if (polyline.Closed)
        {
            path.Close();
            if (polyline.Filled)
            {
                context.Canvas.DrawPath(path, context.Paper);
            }
        }

        context.Canvas.DrawPath(path, context.Stroke(polyline.Pen));
    }
}

/// <summary>CR-35 step 6: a circle, filled with the paper when the element says so.</summary>
internal sealed class CircleElementPainter : IFrameElementPainter
{
    public bool CanPaint(FrameElement element) => element is CircleElement;

    public void Paint(FramePaintContext context, FrameElement element, Point2 origin)
    {
        var circle = (CircleElement)element;
        var centre = context.ToScreen(origin, circle.X, circle.Y);
        var radius = (float)(circle.Radius * context.Viewport.Zoom);
        if (circle.Filled)
        {
            context.Canvas.DrawCircle((float)centre.X, (float)centre.Y, radius, context.Paper);
        }

        context.Canvas.DrawCircle((float)centre.X, (float)centre.Y, radius, context.Stroke(circle.Pen));
    }
}

/// <summary>CR-35 step 6: a part of a circle, drawn in short straight pieces (as a symbol's arc is) so it prints the same everywhere.</summary>
internal sealed class ArcElementPainter : IFrameElementPainter
{
    private const int Segments = 48;

    public bool CanPaint(FrameElement element) => element is ArcElement;

    public void Paint(FramePaintContext context, FrameElement element, Point2 origin)
    {
        var arc = (ArcElement)element;
        using var path = new SKPath();
        for (var i = 0; i <= Segments; i++)
        {
            var radians = (arc.StartDeg + (arc.SweepDeg * i / Segments)) * Math.PI / 180;
            var at = context.ToScreen(origin, arc.X + (arc.Radius * Math.Cos(radians)), arc.Y + (arc.Radius * Math.Sin(radians)));
            if (i == 0)
            {
                path.MoveTo((float)at.X, (float)at.Y);
            }
            else
            {
                path.LineTo((float)at.X, (float)at.Y);
            }
        }

        context.Canvas.DrawPath(path, context.Stroke(arc.Pen));
    }
}

/// <summary>Draws a <see cref="TextElement"/>: its expression made into words, shrunk to its maximum width, set on its anchor.</summary>
internal sealed class TextElementPainter : IFrameElementPainter
{
    private const float MinShrinkWidthPixels = 10f;

    public bool CanPaint(FrameElement element) => element is TextElement;

    public void Paint(FramePaintContext context, FrameElement element, Point2 origin)
    {
        if (!context.ShowText)
        {
            return;
        }

        var text = (TextElement)element;
        var shown = context.Content.Evaluate(text.Text);
        if (shown.Length == 0)
        {
            return;
        }

        var at = context.ToScreen(origin, text.X, text.Y);
        var font = context.Font(text.HeightMm);
        SKFont? shrunk = null;
        try
        {
            var width = font.MeasureText(shown);
            var limit = (float)(text.MaxWidthMm * context.Viewport.Zoom);
            if (text.MaxWidthMm > 0 && width > limit && limit > MinShrinkWidthPixels)
            {
                shrunk = new SKFont(font.Typeface, font.Size * (limit / width));
                font = shrunk;
                width = font.MeasureText(shown);
            }

            var x = (float)at.X - (Horizontal(text.Anchor) * width);
            var baseline = (float)at.Y + Vertical(text.Anchor, font.Metrics);
            var canvas = context.Canvas;
            if (text.RotationDeg == 0)
            {
                canvas.DrawText(shown, x, baseline, font, context.TextPaint(text.Role));
                return;
            }

            canvas.Save();
            canvas.RotateDegrees((float)-text.RotationDeg, (float)at.X, (float)at.Y);
            canvas.DrawText(shown, x, baseline, font, context.TextPaint(text.Role));
            canvas.Restore();
        }
        finally
        {
            shrunk?.Dispose();
        }
    }

    /// <summary>How much of the text's width lies left of the anchor: 0 for a left anchor, a half for a centre, all for a right one.</summary>
    private static float Horizontal(TextAnchor anchor) => anchor switch
    {
        TextAnchor.TopCenter or TextAnchor.Center or TextAnchor.BottomCenter => 0.5f,
        TextAnchor.TopRight or TextAnchor.MiddleRight or TextAnchor.BottomRight => 1f,
        _ => 0f,
    };

    /// <summary>The distance from the anchor (screen y) to the baseline.</summary>
    private static float Vertical(TextAnchor anchor, SKFontMetrics metrics) => anchor switch
    {
        TextAnchor.TopLeft or TextAnchor.TopCenter or TextAnchor.TopRight => -metrics.Ascent,
        TextAnchor.MiddleLeft or TextAnchor.Center or TextAnchor.MiddleRight => -(metrics.Ascent + metrics.Descent) / 2f,
        _ => -metrics.Descent,
    };
}
