// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

[Flags]
public enum ToolModifiers
{
    None = 0,
    Shift = 1,
    Alt = 2,
    Ctrl = 4,
}

/// <summary>The keys a drawing tool takes (CE-11).</summary>
public enum ToolKey
{
    Enter,
    Backspace,
    Close,
}

/// <summary>What a press or a key finished: a shape to add (its name says the undo step), or a place where a text goes.</summary>
public sealed record ToolResult(Primitive? Shape, string ShapeName, Point2? TextAt = null);

/// <summary>
/// A drawing tool as a gesture state machine (D-90): pointer presses and moves in world millimetres, a few keys, a
/// rubber band to show, a prompt, and - when a shape is finished - the shape. It knows no screen and no session; the
/// editor turns a finished shape into one named edit. Every tool stays armed after a shape (CE-11).
/// </summary>
public interface IDrawTool
{
    string Id { get; }

    /// <summary>What the next click does (the prompt line).</summary>
    string Prompt { get; }

    /// <summary>The rubber band: polylines in world coordinates.</summary>
    IReadOnlyList<IReadOnlyList<Point2>> Preview { get; }

    /// <summary>A shape is in progress (Esc then discards it rather than leaving the tool).</summary>
    bool IsBusy { get; }

    ToolResult? Press(Point2 at, ToolModifiers modifiers);

    void Hover(Point2 at, ToolModifiers modifiers);

    ToolResult? Key(ToolKey key);

    /// <summary>Esc: the shape in progress goes; the tool stays armed.</summary>
    void Cancel();
}

/// <summary>The drawing tools by id and key (CE-10): <c>L</c> line, <c>P</c> polyline, <c>B</c> rectangle, <c>C</c>
/// circle, <c>E</c> ellipse, <c>A</c> arc, <c>T</c> text.</summary>
public static class DrawTools
{
    public const string Line = "line";
    public const string Polyline = "polyline";
    public const string Rectangle = "rect";
    public const string Circle = "circle";
    public const string Ellipse = "ellipse";
    public const string Arc = "arc";
    public const string Text = "text";

    public static IReadOnlyList<string> Ids { get; } = [Line, Polyline, Rectangle, Circle, Ellipse, Arc, Text];

    /// <param name="id">One of <see cref="Ids"/>.</param>
    /// <param name="grid">The host's snap grid; the component editor's when null.</param>
    public static IDrawTool? Create(string id, SnapGrid? grid = null) => Make(id, grid ?? SnapGrid.Default);

    private static IDrawTool? Make(string id, SnapGrid grid) => id switch
    {
        Line => new LineTool(grid),
        Polyline => new PolylineTool(grid),
        Rectangle => new TwoPointTool(grid, Rectangle, DrawingStrings.ShapeRectangle, DrawingStrings.PromptRect1, DrawingStrings.PromptRect2,
            (a, b) => new RectanglePrimitive(a, b), (a, b) => [a, new(b.X, a.Y), b, new(a.X, b.Y), a]),
        Circle => new TwoPointTool(grid, Circle, DrawingStrings.ShapeCircle, DrawingStrings.PromptCircle1, DrawingStrings.PromptCircle2,
            (c, p) => Distance(c, p) > 0 ? new CirclePrimitive(c, Distance(c, p)) : null, (c, p) => Ring(c, Distance(c, p), Distance(c, p))),
        Ellipse => new EllipseTool(grid),
        Arc => new ArcTool(grid),
        Text => new TextTool(grid),
        _ => null,
    };

    /// <summary>A tool's id from its one-key shortcut, or null.</summary>
    public static string? FromKey(char key) => char.ToUpperInvariant(key) switch
    {
        'L' => Line,
        'P' => Polyline,
        'B' => Rectangle,
        'C' => Circle,
        'E' => Ellipse,
        'A' => Arc,
        'T' => Text,
        _ => null,
    };

    /// <summary>The distance between two points.</summary>
    public static double Distance(Point2 a, Point2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    /// <summary>An ellipse (or a part of one) as a polyline, for a rubber band.</summary>
    public static IReadOnlyList<Point2> Ring(Point2 c, double rx, double ry, double startDeg = 0, double sweepDeg = 360)
    {
        var steps = Math.Max(4, (int)Math.Ceiling(Math.Abs(sweepDeg) / 10));
        return [.. Enumerable.Range(0, steps + 1).Select(i =>
        {
            var a = (startDeg + (sweepDeg * i / steps)) * Math.PI / 180;
            return new Point2(c.X + (rx * Math.Cos(a)), c.Y + (ry * Math.Sin(a)));
        })];
    }

    private sealed class LineTool(SnapGrid grid) : IDrawTool
    {
        private Point2? _start;
        private Point2 _at;

        public string Id => Line;

        public string Prompt => _start is null ? DrawingStrings.PromptLine1 : DrawingStrings.PromptLine2;

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => _start is { } s ? [[s, _at]] : [];

        public bool IsBusy => _start is not null;

        public ToolResult? Press(Point2 at, ToolModifiers modifiers)
        {
            var p = End(at, modifiers);
            if (_start is not { } start)
            {
                _start = p;
                _at = p;
                return null;
            }

            _start = null;
            return start == p ? null : new ToolResult(new LinePrimitive(start, p), DrawingStrings.ShapeLine);
        }

        public void Hover(Point2 at, ToolModifiers modifiers) => _at = End(at, modifiers);

        public ToolResult? Key(ToolKey key) => null;

        public void Cancel() => _start = null;

        private Point2 End(Point2 at, ToolModifiers modifiers)
        {
            var p = grid.Snap(at, modifiers);
            return _start is { } s && modifiers.HasFlag(ToolModifiers.Shift) ? DrawSnap.Angle45(s, p) : p;
        }
    }

    private sealed class PolylineTool(SnapGrid grid) : IDrawTool
    {
        private readonly List<Point2> _points = [];
        private Point2 _at;

        public string Id => Polyline;

        public string Prompt => DrawingStrings.PromptPolyline;

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => _points.Count == 0 ? [] : [[.. _points, _at]];

        public bool IsBusy => _points.Count > 0;

        public ToolResult? Press(Point2 at, ToolModifiers modifiers)
        {
            var p = Next(at, modifiers);
            if (_points.Count == 0 || _points[^1] != p)
            {
                _points.Add(p);
            }

            _at = p;
            return null;
        }

        public void Hover(Point2 at, ToolModifiers modifiers) => _at = Next(at, modifiers);

        public ToolResult? Key(ToolKey key)
        {
            switch (key)
            {
                case ToolKey.Backspace when _points.Count > 0:
                    _points.RemoveAt(_points.Count - 1);
                    return null;
                case ToolKey.Enter when _points.Count >= 2:
                    return Finish(closed: false);
                case ToolKey.Close when _points.Count >= 3:
                    return Finish(closed: true);
                default:
                    return null;
            }
        }

        public void Cancel() => _points.Clear();

        private ToolResult Finish(bool closed)
        {
            var shape = new PolylinePrimitive([.. _points], closed);
            _points.Clear();
            return new ToolResult(shape, DrawingStrings.ShapePolyline);
        }

        private Point2 Next(Point2 at, ToolModifiers modifiers)
        {
            var p = grid.Snap(at, modifiers);
            return _points.Count > 0 && modifiers.HasFlag(ToolModifiers.Shift) ? DrawSnap.Angle45(_points[^1], p) : p;
        }
    }

    /// <summary>Two clicks: a rectangle (corner, opposite corner) or a circle (centre, a point on it).</summary>
    private sealed class TwoPointTool(
        SnapGrid grid, string id, string name, string prompt1, string prompt2, Func<Point2, Point2, Primitive?> make, Func<Point2, Point2, IReadOnlyList<Point2>> preview) : IDrawTool
    {
        private Point2? _first;
        private Point2 _at;

        public string Id => id;

        public string Prompt => _first is null ? prompt1 : prompt2;

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => _first is { } f ? [preview(f, _at)] : [];

        public bool IsBusy => _first is not null;

        public ToolResult? Press(Point2 at, ToolModifiers modifiers)
        {
            var p = grid.Snap(at, modifiers);
            if (_first is not { } first)
            {
                _first = p;
                _at = p;
                return null;
            }

            _first = null;
            return first == p || make(first, p) is not { } shape ? null : new ToolResult(shape, name);
        }

        public void Hover(Point2 at, ToolModifiers modifiers) => _at = grid.Snap(at, modifiers);

        public ToolResult? Key(ToolKey key) => null;

        public void Cancel() => _first = null;
    }

    /// <summary>Centre, then the X radius, then the Y radius.</summary>
    private sealed class EllipseTool(SnapGrid grid) : IDrawTool
    {
        private readonly List<Point2> _points = [];
        private Point2 _at;

        public string Id => Ellipse;

        public string Prompt => _points.Count switch
        {
            0 => DrawingStrings.PromptEllipse1,
            1 => DrawingStrings.PromptEllipse2,
            _ => DrawingStrings.PromptEllipse3,
        };

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => _points.Count switch
        {
            0 => [],
            1 => [Ring(_points[0], Math.Abs(_at.X - _points[0].X), Math.Abs(_at.X - _points[0].X))],
            _ => [Ring(_points[0], Rx, Math.Abs(_at.Y - _points[0].Y))],
        };

        public bool IsBusy => _points.Count > 0;

        private double Rx => Math.Abs(_points[1].X - _points[0].X);

        public ToolResult? Press(Point2 at, ToolModifiers modifiers)
        {
            var p = grid.Snap(at, modifiers);
            _at = p;
            if (_points.Count < 2)
            {
                _points.Add(p);
                return null;
            }

            var (center, rx, ry) = (_points[0], Rx, Math.Abs(p.Y - _points[0].Y));
            _points.Clear();
            return rx > 0 && ry > 0 ? new ToolResult(new EllipsePrimitive(center, rx, ry), DrawingStrings.ShapeEllipse) : null;
        }

        public void Hover(Point2 at, ToolModifiers modifiers) => _at = grid.Snap(at, modifiers);

        public ToolResult? Key(ToolKey key) => null;

        public void Cancel() => _points.Clear();
    }

    /// <summary>Start, end, then a point on the arc: the circle through the three.</summary>
    private sealed class ArcTool(SnapGrid grid) : IDrawTool
    {
        private readonly List<Point2> _points = [];
        private Point2 _at;

        public string Id => Arc;

        public string Prompt => _points.Count switch
        {
            0 => DrawingStrings.PromptArc1,
            1 => DrawingStrings.PromptArc2,
            _ => DrawingStrings.PromptArc3,
        };

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => _points.Count switch
        {
            0 => [],
            1 => [[_points[0], _at]],
            _ => Through(_points[0], _points[1], _at) is { } arc ? [Ring(arc.Center, arc.Radius, arc.Radius, arc.StartAngleDeg, arc.SweepAngleDeg)] : [[_points[0], _points[1]]],
        };

        public bool IsBusy => _points.Count > 0;

        public ToolResult? Press(Point2 at, ToolModifiers modifiers)
        {
            var p = grid.Snap(at, modifiers);
            _at = p;
            if (_points.Count < 2)
            {
                _points.Add(p);
                return null;
            }

            var arc = Through(_points[0], _points[1], p);
            _points.Clear();
            return arc is null ? null : new ToolResult(arc, DrawingStrings.ShapeArc);
        }

        public void Hover(Point2 at, ToolModifiers modifiers) => _at = grid.Snap(at, modifiers);

        public ToolResult? Key(ToolKey key) => null;

        public void Cancel() => _points.Clear();

        /// <summary>The arc from <paramref name="start"/> to <paramref name="end"/> passing <paramref name="via"/>; null
        /// when the three points are on one line.</summary>
        public static ArcPrimitive? Through(Point2 start, Point2 end, Point2 via)
        {
            var d = 2 * ((start.X * (end.Y - via.Y)) + (end.X * (via.Y - start.Y)) + (via.X * (start.Y - end.Y)));
            if (Math.Abs(d) < 1e-9)
            {
                return null;
            }

            static double Sq(Point2 p) => (p.X * p.X) + (p.Y * p.Y);
            var cx = ((Sq(start) * (end.Y - via.Y)) + (Sq(end) * (via.Y - start.Y)) + (Sq(via) * (start.Y - end.Y))) / d;
            var cy = ((Sq(start) * (via.X - end.X)) + (Sq(end) * (start.X - via.X)) + (Sq(via) * (end.X - start.X))) / d;
            var center = new Point2(cx, cy);
            double Angle(Point2 p) => Math.Atan2(p.Y - cy, p.X - cx) * 180 / Math.PI;
            var a0 = Angle(start);
            var sweep = Normal(Angle(end) - a0);
            var viaSweep = Normal(Angle(via) - a0);
            if (viaSweep > sweep)
            {
                sweep -= 360; // the arc goes the other way round, through the third point
            }

            return new ArcPrimitive(center, Distance(center, start), Normal(a0), sweep);
        }

        private static double Normal(double degrees) => ((degrees % 360) + 360) % 360;
    }

    /// <summary>Text: a click says where; the editor asks the text (fixed text only, CE-11).</summary>
    private sealed class TextTool(SnapGrid grid) : IDrawTool
    {
        public string Id => Text;

        public string Prompt => DrawingStrings.PromptText;

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => [];

        public bool IsBusy => false;

        public ToolResult? Press(Point2 at, ToolModifiers modifiers) => new(null, DrawingStrings.ShapeText, grid.Snap(at, modifiers));

        public void Hover(Point2 at, ToolModifiers modifiers)
        {
        }

        public ToolResult? Key(ToolKey key) => null;

        public void Cancel()
        {
        }
    }
}
