// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>
/// ADR 0022: the free drawing of one host, driven by pointer and keys in world millimetres. It keeps the active tool, the selection, the
/// window being dragged and the shapes being moved, and turns each finished gesture into ONE named <see cref="DrawingEdit"/> for the host.
/// It knows no screen (the host's view shows <see cref="Preview"/>, <see cref="Window"/> and <see cref="Prompt"/>) and no document.
/// <para>
/// Without a tool it selects: a press on a shape selects it (Shift or Ctrl adds or takes it away) and dragging moves the selection; a press
/// on nothing drags a window - left to right takes the shapes inside it, right to left the shapes it touches. Esc ends what is going on:
/// a shape being drawn, then the tool, then the selection.
/// </para>
/// </summary>
public sealed class DrawingController
{
    private readonly IDrawingTarget _target;
    private HashSet<int> _selection = [];
    private Point2? _pressAt;
    private bool _dragging;
    private bool _windowing;
    private double _tolerance = 1;

    public DrawingController(IDrawingTarget target)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
    }

    /// <summary>Raised whenever what is shown changes (tool, selection, rubber band, window, prompt).</summary>
    public event EventHandler? Changed;

    /// <summary>A text tool asked for a text at this point: the host opens its text box there and adds the text it is given.</summary>
    public event EventHandler<Point2>? TextRequested;

    /// <summary>The active drawing tool; null while selecting.</summary>
    public IDrawTool? Tool { get; private set; }

    public IReadOnlySet<int> Selection => _selection;

    /// <summary>The shapes being moved, at where they would land (a drag shows them before it ends).</summary>
    public Point2 DragOffset { get; private set; }

    /// <summary>The window being dragged, in world mm; null when there is none.</summary>
    public Rect2? Window { get; private set; }

    /// <summary>The window takes only what is inside it (dragged left to right); else what it touches.</summary>
    public bool WindowIsInside { get; private set; }

    /// <summary>What to draw over the drawing: the tool's rubber band, or the outlines of the shapes being moved.</summary>
    public IReadOnlyList<IReadOnlyList<Point2>> Preview => Tool is { } tool ? tool.Preview : _dragging ? MovedOutlines() : [];

    /// <summary>What the next press does; empty while selecting.</summary>
    public string Prompt => Tool?.Prompt ?? string.Empty;

    /// <summary>Arms a drawing tool (one of <see cref="DrawTools.Ids"/>), or goes back to selecting with null. The host offers the tools it allows.</summary>
    public void SetTool(string? id)
    {
        Tool?.Cancel();
        Tool = id is null ? null : DrawTools.Create(id, _target.Grid);
        EndGesture();
        Raise();
    }

    /// <param name="at">Where, in world mm.</param>
    /// <param name="modifiers">The keys held.</param>
    /// <param name="tolerance">How near a press must be to a shape to pick it, in world mm (a few pixels at the current zoom).</param>
    public void Press(Point2 at, ToolModifiers modifiers, double tolerance)
    {
        _tolerance = Math.Max(tolerance, 1e-6);
        if (Tool is { } tool)
        {
            Finish(tool.Press(at, modifiers));
            Raise();
            return;
        }

        _pressAt = at;
        var hit = HitAt(at);
        var toggles = modifiers.HasFlag(ToolModifiers.Shift) || modifiers.HasFlag(ToolModifiers.Ctrl);
        if (hit is { } index)
        {
            if (toggles)
            {
                if (!_selection.Remove(index))
                {
                    _selection.Add(index);
                }
            }
            else if (!_selection.Contains(index))
            {
                _selection = [index];
            }
        }
        else
        {
            if (!toggles)
            {
                _selection = [];
            }

            _windowing = true;
        }

        Raise();
    }

    public void Move(Point2 at, ToolModifiers modifiers)
    {
        if (Tool is { } tool)
        {
            tool.Hover(at, modifiers);
            Raise();
            return;
        }

        if (_pressAt is not { } from)
        {
            return;
        }

        if (_windowing)
        {
            Window = new Rect2(Math.Min(from.X, at.X), Math.Min(from.Y, at.Y), Math.Max(from.X, at.X), Math.Max(from.Y, at.Y));
            WindowIsInside = at.X >= from.X;
        }
        else if (_selection.Count > 0 && (_dragging || DrawTools.Distance(from, at) > _tolerance))
        {
            _dragging = true;
            DragOffset = _target.Grid.Snap(at, modifiers) - _target.Grid.Snap(from, modifiers);
        }

        Raise();
    }

    public void Release(Point2 at, ToolModifiers modifiers)
    {
        if (Tool is not null)
        {
            return;
        }

        if (_dragging && DragOffset != Point2.Origin)
        {
            _target.Apply(new MoveShapes(new HashSet<int>(_selection), DragOffset, Count(DrawingStrings.StepMove, _selection.Count)));
        }
        else if (_windowing && Window is { } window)
        {
            foreach (var index in InWindow(window, WindowIsInside))
            {
                _selection.Add(index);
            }
        }

        EndGesture();
        Raise();
    }

    /// <summary>Enter, Backspace or Close for the tool being used.</summary>
    public void Key(ToolKey key)
    {
        if (Tool is { } tool)
        {
            Finish(tool.Key(key));
            Raise();
        }
    }

    /// <summary>Esc: the shape being drawn goes; else the tool; else the selection.</summary>
    public void Escape()
    {
        if (Tool is { IsBusy: true } busy)
        {
            busy.Cancel();
        }
        else if (Tool is not null)
        {
            Tool = null;
        }
        else
        {
            _selection = [];
        }

        EndGesture();
        Raise();
    }

    /// <summary>Selects these shapes (from a list, a search), and only these.</summary>
    public void Select(IEnumerable<int> indexes)
    {
        ArgumentNullException.ThrowIfNull(indexes);
        _selection = [.. indexes.Where(i => i >= 0 && i < _target.Shapes.Count)];
        Raise();
    }

    public void SelectAll() => Select(Enumerable.Range(0, _target.Shapes.Count));

    /// <summary>Moves the selection by a step (the arrow keys; Shift ten steps, as the host decides).</summary>
    public void Nudge(Point2 by)
    {
        if (_selection.Count > 0 && by != Point2.Origin)
        {
            _target.Apply(new MoveShapes(new HashSet<int>(_selection), by, Count(DrawingStrings.StepMove, _selection.Count)));
        }
    }

    public void Delete()
    {
        if (_selection.Count == 0)
        {
            return;
        }

        var gone = new HashSet<int>(_selection);
        _selection = [];
        _target.Apply(new DeleteShapes(gone, Count(DrawingStrings.StepDelete, gone.Count)));
        Raise();
    }

    /// <summary>A quarter turn of the selection, counter-clockwise about the centre of its box, snapped to the grid.</summary>
    public void Turn() => Transform(DrawingStrings.StepTurn, (shape, centre) => PrimitiveGeometry.Turn(shape, centre));

    /// <summary>The selection mirrored left / right about the centre of its box.</summary>
    public void Mirror() => Transform(DrawingStrings.StepMirror, (shape, centre) => PrimitiveGeometry.Mirror(shape, centre.X));

    /// <summary>Copies of the selection, moved by <paramref name="by"/> (Duplicate), selected afterwards.</summary>
    public void Duplicate(Point2 by)
    {
        if (_selection.Count == 0)
        {
            return;
        }

        var first = _target.Shapes.Count;
        var copies = _selection.Order().Select(i => PrimitiveGeometry.Move(_target.Shapes[i], by)).ToList();
        _target.Apply(new AddShapes(copies, Count(DrawingStrings.StepDuplicate, copies.Count)));
        Select(Enumerable.Range(first, copies.Count));
    }

    private void Transform(string step, Func<Primitive, Point2, Primitive> change)
    {
        if (_selection.Count == 0 || SelectionBox() is not { } box)
        {
            return;
        }

        var centre = _target.Grid.Snap(new Point2((box.MinX + box.MaxX) / 2, (box.MinY + box.MaxY) / 2), ToolModifiers.None);
        var changed = _selection.ToDictionary(i => i, i => change(_target.Shapes[i], centre));
        _target.Apply(new ReplaceShapes(changed, Count(step, changed.Count)));
    }

    private void Finish(ToolResult? result)
    {
        if (result is null)
        {
            return;
        }

        if (result.Shape is { } shape)
        {
            _target.Apply(new AddShapes([shape], DrawingStrings.Format(DrawingStrings.StepAdd, result.ShapeName)));
        }
        else if (result.TextAt is { } at)
        {
            TextRequested?.Invoke(this, at);
        }
    }

    /// <summary>The top-most shape within the tolerance of <paramref name="at"/>.</summary>
    private int? HitAt(Point2 at)
    {
        var shapes = _target.Shapes;
        int? best = null;
        var bestDistance = _tolerance;
        for (var i = shapes.Count - 1; i >= 0; i--)
        {
            var distance = PrimitiveGeometry.Distance(shapes[i], at);
            if (distance < bestDistance || (best is null && distance <= bestDistance))
            {
                best = i;
                bestDistance = distance;
                if (distance == 0)
                {
                    break;
                }
            }
        }

        return best;
    }

    private IEnumerable<int> InWindow(Rect2 window, bool inside)
    {
        var shapes = _target.Shapes;
        for (var i = 0; i < shapes.Count; i++)
        {
            if (PrimitiveGeometry.Bounds(shapes[i]) is not { } box)
            {
                continue;
            }

            var taken = inside
                ? box.MinX >= window.MinX && box.MaxX <= window.MaxX && box.MinY >= window.MinY && box.MaxY <= window.MaxY
                : box.MinX <= window.MaxX && box.MaxX >= window.MinX && box.MinY <= window.MaxY && box.MaxY >= window.MinY;
            if (taken)
            {
                yield return i;
            }
        }
    }

    private Rect2? SelectionBox()
    {
        var points = _selection.Where(i => i < _target.Shapes.Count).SelectMany(i => PrimitiveGeometry.PointsOf(_target.Shapes[i])).ToList();
        return points.Count == 0 ? null : new Rect2(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
    }

    private List<IReadOnlyList<Point2>> MovedOutlines()
    {
        var outlines = new List<IReadOnlyList<Point2>>();
        foreach (var index in _selection.Where(i => i < _target.Shapes.Count))
        {
            if (PrimitiveGeometry.Bounds(PrimitiveGeometry.Move(_target.Shapes[index], DragOffset)) is { } b)
            {
                outlines.Add([new(b.MinX, b.MinY), new(b.MaxX, b.MinY), new(b.MaxX, b.MaxY), new(b.MinX, b.MaxY), new(b.MinX, b.MinY)]);
            }
        }

        return outlines;
    }

    private void EndGesture()
    {
        _pressAt = null;
        _dragging = false;
        _windowing = false;
        DragOffset = Point2.Origin;
        Window = null;
    }

    private static string Count(string step, int count) => DrawingStrings.Format(step, count.ToString(CultureInfo.InvariantCulture));

    private void Raise() => Changed?.Invoke(this, EventArgs.Empty);
}
