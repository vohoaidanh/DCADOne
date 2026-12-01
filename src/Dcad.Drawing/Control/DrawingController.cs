// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>
/// ADR 0022: the free drawing of one host, driven by pointer and keys in world millimetres. It keeps the active tool, the selection (by
/// item id), the window being dragged and the items being moved, and turns each finished gesture into ONE named <see cref="DrawingEdit"/>
/// that the host reviews (<see cref="IDrawingTarget.Review"/>) and then makes (<see cref="IDrawingTarget.Apply"/>). It knows no screen
/// (the host's view shows <see cref="Preview"/>, <see cref="Window"/>, <see cref="Prompt"/> and <see cref="Note"/>) and no document.
/// <para>
/// Without a tool it selects: a press on an item selects it (Shift or Ctrl adds or takes it away) and dragging moves the selection; a
/// press on nothing drags a window - left to right takes the items inside it, right to left the items it touches. Esc ends what is going
/// on: a shape being drawn, then the tool, then the selection. Locked items are selected but never changed; fixed items are never picked.
/// </para>
/// </summary>
public sealed class DrawingController
{
    private readonly IDrawingTarget _target;
    private HashSet<string> _selection = [];
    private IReadOnlyList<DrawingItem>? _seen;
    private Dictionary<string, (int Order, DrawingItem Item)> _byId = [];
    private Point2? _pressAt;
    private Point2 _dragBase;
    private Point2 _pointer;
    private Func<bool> _objectSnapsOn = static () => true;
    private bool _dragging;
    private bool _windowing;
    private double _tolerance = 1;
    private (string Id, int Index, Primitive Shape)? _grip;
    private Primitive? _reshaped;

    public DrawingController(IDrawingTarget target)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
    }

    /// <summary>Raised whenever what is shown changes (tool, selection, rubber band, window, prompt, note).</summary>
    public event EventHandler? Changed;

    /// <summary>A text tool asked for a text at this point: the host opens its text box there and adds the text through <see cref="Add"/>.</summary>
    public event EventHandler<Point2>? TextRequested;

    /// <summary>The active drawing tool; null while selecting.</summary>
    public IDrawTool? Tool { get; private set; }

    /// <summary>The ids of the selected items that are still in the drawing (an undo or another change may have taken some away).</summary>
    public IReadOnlySet<string> Selection
    {
        get
        {
            Sync();
            return _selection;
        }
    }

    /// <summary>The selected items the controller may change (not locked).</summary>
    public IReadOnlySet<string> Editable => Selection.Where(id => _byId[id].Item.IsEditable).ToHashSet(StringComparer.Ordinal);

    /// <summary>The items being moved, at where they would land (a drag shows them before it ends).</summary>
    public Point2 DragOffset { get; private set; }

    /// <summary>The host would refuse the drag shown now (the view marks it; <see cref="Note"/> says why).</summary>
    public bool DragRefused { get; private set; }

    /// <summary>The window being dragged, in world mm; null when there is none.</summary>
    public Rect2? Window { get; private set; }

    /// <summary>The window takes only what is inside it (dragged left to right); else what it touches.</summary>
    public bool WindowIsInside { get; private set; }

    /// <summary>What to draw over the drawing: the tool's rubber band, or the outlines of the items being moved.</summary>
    public IReadOnlyList<IReadOnlyList<Point2>> Preview =>
        Tool is { } tool ? tool.Preview
        : _grip is not null ? (_reshaped is { } shape ? [PrimitiveGrips.Outline(shape)] : [])
        : _dragging ? MovedOutlines() : [];

    /// <summary>The most selected items whose grips are shown (a larger selection is moved, not reshaped).</summary>
    public const int MaxGripItems = 20;

    /// <summary>The grips of the selected items the host lets be reshaped (<see cref="IDrawingTarget.CanReshape"/>), while selecting.</summary>
    public IReadOnlyList<Point2> Grips
    {
        get
        {
            var editable = Editable;
            if (Tool is not null || _dragging || _grip is not null || editable.Count > MaxGripItems)
            {
                return [];
            }

            return [.. editable.Select(id => _byId[id].Item).Where(_target.CanReshape).SelectMany(i => PrimitiveGrips.Points(i.Shape))];
        }
    }

    /// <summary>Object snaps (end, middle, centre, crossing, the host's points) win over the grid near the pointer while drawing, dragging
    /// or reshaping; off, only the grid is used (the status bar's SNAP).</summary>
    public bool UseObjectSnaps
    {
        get => _objectSnapsOn();
        set => _objectSnapsOn = value ? static () => true : static () => false;
    }

    /// <summary>Object snaps follow a switch the host keeps (the status bar's SNAP, F3), read at every gesture - nothing to unsubscribe.</summary>
    public void FollowObjectSnaps(Func<bool> on) => _objectSnapsOn = on ?? throw new ArgumentNullException(nameof(on));

    /// <summary>The object snap point the pointer is on now (a view marks it); null when the grid is used.</summary>
    public ObjectSnapPoint? SnapMark { get; private set; }

    /// <summary>The host's grid (a view nudges by its step).</summary>
    public SnapGrid Grid => _target.Grid;

    /// <summary>The boxes of the selected items, as closed outlines - what a view marks as selected (hidden while they are dragged).</summary>
    public IReadOnlyList<IReadOnlyList<Point2>> SelectionOutlines => _dragging ? [] : Outlines(Selection, Point2.Origin);

    /// <summary>What the next press does, with what is typed (<see cref="Typed"/>); empty while selecting.</summary>
    public string Prompt => Tool?.Prompt is not { } prompt ? string.Empty
        : Typed.Length > 0 ? DrawingStrings.Format(DrawingStrings.PromptTyped, prompt, Typed) : prompt;

    /// <summary>A point being typed for the tool (<see cref="TypedPoint"/>: <c>25</c>, <c>25&lt;90</c>, <c>@10,5</c>, <c>120,40</c>);
    /// Enter gives it, Backspace takes a character back, Esc drops it.</summary>
    public string Typed { get; private set; } = string.Empty;

    /// <summary>Why the last change was not made (the host's reason, or a lock); empty when nothing was refused. Cleared by the next gesture.</summary>
    public string Note { get; private set; } = string.Empty;

    /// <summary>
    /// Arms a tool the host offers (<see cref="IDrawingTarget.Tools"/>), or goes back to selecting with null. False when the host does
    /// not offer the tool; nothing changes then.
    /// </summary>
    public bool SetTool(string? id)
    {
        var tool = id is null ? null : _target.CreateTool(id);
        if (id is not null && tool is null)
        {
            return false;
        }

        Tool?.Cancel();
        Tool = tool;
        Typed = string.Empty;
        Note = string.Empty;
        EndGesture();
        Raise();
        return true;
    }

    /// <summary>A letter typed on the canvas: arms the host's tool for it. False when the letter is no tool of this host.</summary>
    public bool KeyTool(char key) => _target.ToolForKey(key) is { } id && SetTool(id);

    /// <param name="at">Where, in world mm.</param>
    /// <param name="modifiers">The keys held.</param>
    /// <param name="tolerance">How near a press must be to an item to pick it, in world mm (a few pixels at the current zoom).</param>
    public void Press(Point2 at, ToolModifiers modifiers, double tolerance)
    {
        _tolerance = Math.Max(tolerance, 1e-6);
        Note = string.Empty;
        at = Keep(at);
        if (Tool is { } tool)
        {
            _pointer = at;
            var (point, keys) = Snap(at, modifiers, null);
            Finish(tool.Press(point, keys));
            Raise();
            return;
        }

        Sync();
        _pressAt = at;
        var (from, fromKeys) = Snap(at, modifiers, null); // a drag's base point: on the shape picked, else the grid
        _dragBase = _target.Grid.Snap(from, fromKeys);
        SnapMark = null;
        if (GripAt(at) is { } grip)
        {
            _grip = grip;
            _reshaped = null;
            Raise();
            return;
        }

        var hit = HitAt(at);
        var toggles = modifiers.HasFlag(ToolModifiers.Shift) || modifiers.HasFlag(ToolModifiers.Ctrl);
        if (hit is { } id)
        {
            if (toggles)
            {
                if (!_selection.Remove(id))
                {
                    _selection.Add(id);
                }
            }
            else if (!_selection.Contains(id))
            {
                _selection = new HashSet<string>(StringComparer.Ordinal) { id };
            }
        }
        else
        {
            if (!toggles)
            {
                _selection = new HashSet<string>(StringComparer.Ordinal);
            }

            _windowing = true;
        }

        Raise();
    }

    /// <param name="at">Where, in world mm.</param>
    /// <param name="modifiers">The keys held.</param>
    /// <param name="tolerance">How near an object snap point must be, in world mm; null keeps the last press's.</param>
    public void Move(Point2 at, ToolModifiers modifiers, double? tolerance = null)
    {
        if (tolerance is { } near)
        {
            _tolerance = Math.Max(near, 1e-6);
        }

        at = Keep(at);
        if (Tool is { } tool)
        {
            _pointer = at;
            var (point, keys) = Snap(at, modifiers, null);
            tool.Hover(point, keys);
            ShowTyped(tool);
            Raise();
            return;
        }

        if (_pressAt is not { } from)
        {
            return;
        }

        if (_grip is { } grip)
        {
            var (point, keys) = Snap(at, modifiers, new HashSet<string>(StringComparer.Ordinal) { grip.Id });
            var reshaped = PrimitiveGrips.Moved(grip.Shape, grip.Index, _target.Grid.Snap(point, keys));
            if (reshaped != _reshaped)
            {
                _reshaped = reshaped;
                var review = reshaped is null || reshaped == grip.Shape ? null : _target.Review(ReshapeOf(grip.Id, reshaped));
                DragRefused = review?.IsRefused == true;
                Note = review?.Reason ?? string.Empty;
            }
        }
        else if (_windowing)
        {
            Window = new Rect2(Math.Min(from.X, at.X), Math.Min(from.Y, at.Y), Math.Max(from.X, at.X), Math.Max(from.Y, at.Y));
            WindowIsInside = at.X >= from.X;
        }
        else if (Selection.Count > 0 && (_dragging || DrawTools.Distance(from, at) > _tolerance))
        {
            var editable = Editable;
            if (editable.Count == 0)
            {
                Note = DrawingStrings.NoteLocked;
            }
            else
            {
                _dragging = true;
                var (point, keys) = Snap(at, modifiers, editable); // the items moved are no target of their own
                var offset = _target.Grid.Snap(point, keys) - _dragBase;
                if (offset != DragOffset)
                {
                    DragOffset = offset;
                    var review = offset == Point2.Origin ? null : _target.Review(MoveOf(editable, offset));
                    DragRefused = review?.IsRefused == true;
                    Note = review?.Reason ?? string.Empty;
                }
            }
        }

        Raise();
    }

    public void Release(Point2 at, ToolModifiers modifiers)
    {
        if (Tool is not null)
        {
            return;
        }

        if (_grip is { } grip)
        {
            if (_reshaped is { } reshaped && reshaped != grip.Shape)
            {
                Submit(ReshapeOf(grip.Id, reshaped));
            }
        }
        else if (_dragging && DragOffset != Point2.Origin)
        {
            Submit(MoveOf(Editable, DragOffset));
        }
        else if (_windowing && Window is { } window)
        {
            foreach (var id in InWindow(window, WindowIsInside))
            {
                _selection.Add(id);
            }
        }

        EndGesture();
        Raise();
    }

    /// <summary>Enter, Backspace or Close for the tool being used.</summary>
    public void Key(ToolKey key)
    {
        if (Tool is not { } tool)
        {
            return;
        }

        if (Typed.Length > 0 && key == ToolKey.Enter)
        {
            GiveTyped(tool);
        }
        else if (Typed.Length > 0 && key == ToolKey.Backspace)
        {
            Typed = Typed[..^1];
            Note = string.Empty;
            ShowTyped(tool);
        }
        else
        {
            Finish(tool.Key(key));
        }

        Raise();
    }

    /// <summary>A character typed on the canvas while a tool is armed: a part of a point (<see cref="TypedPoint.IsPart"/>) is added to
    /// <see cref="Typed"/> and the tool shows where it would go; false for anything else, or while selecting.</summary>
    public bool TypeChar(char c)
    {
        if (Tool is not { } tool || !TypedPoint.IsPart(c))
        {
            return false;
        }

        Typed += c;
        Note = string.Empty;
        ShowTyped(tool);
        Raise();
        return true;
    }

    /// <summary>Esc: the shape being drawn goes; else the tool; else the selection.</summary>
    public void Escape()
    {
        if (Typed.Length > 0)
        {
            Typed = string.Empty; // what is typed goes first; the shape stays
            Note = string.Empty;
            Raise();
            return;
        }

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
            _selection = new HashSet<string>(StringComparer.Ordinal);
        }

        Note = string.Empty;
        EndGesture();
        Raise();
    }

    /// <summary>Selects these items (from a list, a search), and only these; ids the drawing lacks and fixed items are dropped.</summary>
    public void Select(IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        Sync();
        _selection = new HashSet<string>(ids.Where(id => _byId.TryGetValue(id, out var known) && known.Item.IsPickable), StringComparer.Ordinal);
        Raise();
    }

    public void SelectAll() => Select(_target.Items.Select(i => i.Id));

    /// <summary>Adds a shape the host made (the text its text box gave), reviewed like any edit; returns its id, null when refused.</summary>
    public string? Add(Primitive shape, string shapeName)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var added = Submit(new AddShapes([shape], DrawingStrings.Format(DrawingStrings.StepAdd, shapeName)));
        Raise();
        return added is { Count: > 0 } ? added[0] : null;
    }

    /// <summary>Moves the selection by a step (the arrow keys; Shift ten steps, as the host decides).</summary>
    public void Nudge(Point2 by)
    {
        if (by != Point2.Origin && EditableOrNote() is { } editable)
        {
            Submit(MoveOf(editable, by));
            Raise();
        }
    }

    public void Delete()
    {
        if (EditableOrNote() is not { } editable)
        {
            return;
        }

        if (Submit(new DeleteItems(editable, Count(DrawingStrings.StepDelete, editable.Count))) is not null)
        {
            _selection.ExceptWith(editable);
        }

        Raise();
    }

    /// <summary>A quarter turn of the selection, counter-clockwise about the centre of its box, snapped to the grid.</summary>
    public void Turn() => Transform(DrawingStrings.StepTurn, (shape, centre) => PrimitiveGeometry.Turn(shape, centre));

    /// <summary>The selection mirrored left / right about the centre of its box.</summary>
    public void Mirror() => Transform(DrawingStrings.StepMirror, (shape, centre) => PrimitiveGeometry.Mirror(shape, centre.X));

    /// <summary>Copies of the selection, moved by <paramref name="by"/> (Duplicate), selected afterwards.</summary>
    public void Duplicate(Point2 by)
    {
        if (EditableOrNote() is not { } editable)
        {
            return;
        }

        if (Submit(new DuplicateItems(editable, by, Count(DrawingStrings.StepDuplicate, editable.Count))) is { } copies)
        {
            Select(copies);
        }

        Raise();
    }

    /// <summary>
    /// Copy with a step (the rows of a table): <paramref name="count"/> copies of the selection, each <paramref name="step"/> further than
    /// the one before, as one edit; the copies are selected. Nothing for no copies or no step.
    /// </summary>
    public void CopyWithStep(Point2 step, int count)
    {
        if (count < 1 || step == Point2.Origin || EditableOrNote() is not { } editable)
        {
            return;
        }

        if (Submit(new DuplicateItems(editable, step, Count(DrawingStrings.StepCopyWithStep, editable.Count * count), count)) is { } copies)
        {
            Select(copies);
        }

        Raise();
    }

    /// <summary>The boxes of the selected items put on one edge (or the middle) of the selection box, as one edit; two items at least.</summary>
    public void Align(DrawingAlign how)
    {
        if (EditableOrNote() is not { Count: >= 2 } editable || Box(editable) is not { } all)
        {
            return;
        }

        var by = new Dictionary<string, Point2>(StringComparer.Ordinal);
        foreach (var id in editable)
        {
            if (PrimitiveGeometry.Bounds(_byId[id].Item.Shape) is not { } b)
            {
                continue;
            }

            var offset = how switch
            {
                DrawingAlign.Left => new Point2(all.MinX - b.MinX, 0),
                DrawingAlign.Right => new Point2(all.MaxX - b.MaxX, 0),
                DrawingAlign.CentreX => new Point2(((all.MinX + all.MaxX) / 2) - ((b.MinX + b.MaxX) / 2), 0),
                DrawingAlign.Bottom => new Point2(0, all.MinY - b.MinY),
                DrawingAlign.Top => new Point2(0, all.MaxY - b.MaxY),
                _ => new Point2(0, ((all.MinY + all.MaxY) / 2) - ((b.MinY + b.MaxY) / 2)),
            };
            if (offset != Point2.Origin)
            {
                by[id] = offset;
            }
        }

        if (by.Count > 0)
        {
            Submit(new MoveEach(by, Count(DrawingStrings.StepAlign, editable.Count)));
        }

        Raise();
    }

    /// <summary>The selection drawn over everything else.</summary>
    public void BringToFront() => Reorder(toFront: true);

    /// <summary>The selection drawn under everything else.</summary>
    public void SendToBack() => Reorder(toFront: false);

    /// <summary>The selected items locked (picked, never changed) or unlocked; the host keeps the lock (<see cref="DrawingItemAccess.Locked"/>).</summary>
    public void Lock(bool locked)
    {
        var ids = Selection.Where(id => _byId[id].Item.IsEditable == locked).ToHashSet(StringComparer.Ordinal);
        if (ids.Count == 0)
        {
            return;
        }

        Submit(new LockItems(ids, locked, Count(locked ? DrawingStrings.StepLock : DrawingStrings.StepUnlock, ids.Count)));
        Raise();
    }

    private void Reorder(bool toFront)
    {
        if (EditableOrNote() is not { } editable)
        {
            return;
        }

        Submit(new ReorderItems(editable, toFront, Count(toFront ? DrawingStrings.StepToFront : DrawingStrings.StepToBack, editable.Count)));
        Raise();
    }

    private void Transform(string step, Func<Primitive, Point2, Primitive> change)
    {
        if (EditableOrNote() is not { } editable || Box(editable) is not { } box)
        {
            return;
        }

        var centre = _target.Grid.Snap(new Point2((box.MinX + box.MaxX) / 2, (box.MinY + box.MaxY) / 2), ToolModifiers.None);
        var changed = editable.ToDictionary(id => id, id => change(_byId[id].Item.Shape, centre), StringComparer.Ordinal);
        Submit(new ReplaceShapes(changed, Count(step, changed.Count)));
        Raise();
    }

    /// <summary>The typed point, measured from the tool's last point toward the pointer, kept in the host's area; null when it is none.</summary>
    private Point2? TypedAt(IDrawTool tool) =>
        TypedPoint.Parse(Typed)?.Resolve(tool.Anchor, _pointer) is { } point ? Keep(point) : null;

    /// <summary>The tool's rubber band goes to the point typed so far (when it is one).</summary>
    private void ShowTyped(IDrawTool tool)
    {
        if (Typed.Length > 0 && TypedAt(tool) is { } point)
        {
            tool.Hover(point, ToolModifiers.Snapped);
        }
    }

    /// <summary>Enter on a typed point: the tool takes it as a press, as it is (no grid); what cannot be a point is said and kept.</summary>
    private void GiveTyped(IDrawTool tool)
    {
        if (TypedAt(tool) is not { } point)
        {
            Note = DrawingStrings.NoteTypedPoint;
            return;
        }

        Typed = string.Empty;
        Note = string.Empty;
        Finish(tool.Press(point, ToolModifiers.Snapped));
        tool.Hover(point, ToolModifiers.Snapped);
    }

    /// <summary>The host reviews the edit, then makes it; returns the ids it added, or null when it refused (the reason is the note).</summary>
    private IReadOnlyList<string>? Submit(DrawingEdit edit)
    {
        var review = _target.Review(edit);
        Note = review.Reason ?? string.Empty;
        return review.Edit is { } accepted ? _target.Apply(accepted) : null;
    }

    private HashSet<string>? EditableOrNote()
    {
        if (Selection.Count == 0)
        {
            return null;
        }

        var editable = Selection.Where(id => _byId[id].Item.IsEditable).ToHashSet(StringComparer.Ordinal);
        if (editable.Count == 0)
        {
            Note = DrawingStrings.NoteLocked;
            Raise();
            return null;
        }

        return editable;
    }

    private void Finish(ToolResult? result)
    {
        if (result is null)
        {
            return;
        }

        if (result.Shape is { } shape)
        {
            Submit(new AddShapes([shape], DrawingStrings.Format(DrawingStrings.StepAdd, result.ShapeName)));
        }
        else if (result.TextAt is { } at)
        {
            TextRequested?.Invoke(this, at);
        }
    }

    /// <summary>The pickable item within the tolerance of <paramref name="at"/>: the nearest wins, then the one on top.</summary>
    private string? HitAt(Point2 at)
    {
        var near = new Rect2(at.X - _tolerance, at.Y - _tolerance, at.X + _tolerance, at.Y + _tolerance);
        string? best = null;
        var bestDistance = _tolerance;
        var bestOrder = -1;
        foreach (var item in _target.Candidates(near))
        {
            if (!item.IsPickable || !_byId.TryGetValue(item.Id, out var known))
            {
                continue;
            }

            var distance = PrimitiveGeometry.Distance(item.Shape, at);
            if (distance < bestDistance || (distance <= bestDistance && known.Order > bestOrder))
            {
                best = item.Id;
                bestDistance = distance;
                bestOrder = known.Order;
            }
        }

        return best;
    }

    private IEnumerable<string> InWindow(Rect2 window, bool inside)
    {
        foreach (var item in _target.Candidates(window))
        {
            if (!item.IsPickable || !_byId.ContainsKey(item.Id) || PrimitiveGeometry.Bounds(item.Shape) is not { } box)
            {
                continue;
            }

            var taken = inside
                ? box.MinX >= window.MinX && box.MaxX <= window.MaxX && box.MinY >= window.MinY && box.MaxY <= window.MaxY
                : box.MinX <= window.MaxX && box.MaxX >= window.MinX && box.MinY <= window.MaxY && box.MaxY >= window.MinY;
            if (taken)
            {
                yield return item.Id;
            }
        }
    }

    private Rect2? Box(IEnumerable<string> ids)
    {
        var points = ids.SelectMany(id => PrimitiveGeometry.PointsOf(_byId[id].Item.Shape)).ToList();
        return points.Count == 0 ? null : new Rect2(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
    }

    private List<IReadOnlyList<Point2>> MovedOutlines() => Outlines(Editable, DragOffset);

    private List<IReadOnlyList<Point2>> Outlines(IEnumerable<string> ids, Point2 by)
    {
        var outlines = new List<IReadOnlyList<Point2>>();
        foreach (var id in ids)
        {
            if (PrimitiveGeometry.Bounds(PrimitiveGeometry.Move(_byId[id].Item.Shape, by)) is { } b)
            {
                outlines.Add([new(b.MinX, b.MinY), new(b.MaxX, b.MinY), new(b.MaxX, b.MaxY), new(b.MinX, b.MaxY), new(b.MinX, b.MinY)]);
            }
        }

        return outlines;
    }

    /// <summary>
    /// The object snap point near <paramref name="at"/> (not on the items in <paramref name="skip"/>), marked and given to a tool as it is
    /// (<see cref="ToolModifiers.Snapped"/>; Shift's 45° gives way to it); else the pointer and keys unchanged, for the grid.
    /// </summary>
    private (Point2 At, ToolModifiers Modifiers) Snap(Point2 at, ToolModifiers modifiers, IReadOnlySet<string>? skip)
    {
        SnapMark = null;
        if (!UseObjectSnaps)
        {
            return (at, modifiers);
        }

        var near = new Rect2(at.X - _tolerance, at.Y - _tolerance, at.X + _tolerance, at.Y + _tolerance);
        var shapes = _target.Candidates(near).Where(i => skip is null || !skip.Contains(i.Id)).Select(i => i.Shape);
        if (ObjectSnaps.Nearest(shapes, _target.SnapPoints(near), at, _tolerance) is not { } mark)
        {
            return (at, modifiers);
        }

        SnapMark = mark;
        return (Keep(mark.At), (modifiers & ~ToolModifiers.Shift) | ToolModifiers.Snapped);
    }

    /// <summary>Keeps a pointer position inside the host's area.</summary>
    private Point2 Keep(Point2 at) => _target.Area is { } area
        ? new Point2(Math.Clamp(at.X, area.MinX, area.MaxX), Math.Clamp(at.Y, area.MinY, area.MaxY))
        : at;

    /// <summary>Re-reads the host's items when they changed (by any edit, an undo, another view) and drops ids that are gone.</summary>
    private void Sync()
    {
        var items = _target.Items;
        if (ReferenceEquals(items, _seen))
        {
            return;
        }

        _seen = items;
        _byId = new Dictionary<string, (int, DrawingItem)>(items.Count, StringComparer.Ordinal);
        for (var i = 0; i < items.Count; i++)
        {
            _byId[items[i].Id] = (i, items[i]);
        }

        _selection.RemoveWhere(id => !_byId.TryGetValue(id, out var known) || !known.Item.IsPickable);
    }

    /// <summary>The grip of a selected, reshapable item nearest to <paramref name="at"/> within the tolerance.</summary>
    private (string Id, int Index, Primitive Shape)? GripAt(Point2 at)
    {
        if (Grips.Count == 0)
        {
            return null;
        }

        (string, int, Primitive)? best = null;
        var bestDistance = _tolerance;
        foreach (var id in Editable)
        {
            var item = _byId[id].Item;
            if (!_target.CanReshape(item))
            {
                continue;
            }

            var points = PrimitiveGrips.Points(item.Shape);
            for (var i = 0; i < points.Count; i++)
            {
                var distance = DrawTools.Distance(points[i], at);
                if (distance <= bestDistance)
                {
                    best = (id, i, item.Shape);
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    private static ReplaceShapes ReshapeOf(string id, Primitive shape) =>
        new(new Dictionary<string, Primitive>(StringComparer.Ordinal) { [id] = shape }, Count(DrawingStrings.StepReshape, 1));

    private static MoveItems MoveOf(IReadOnlySet<string> ids, Point2 by) =>
        new(new HashSet<string>(ids, StringComparer.Ordinal), by, Count(DrawingStrings.StepMove, ids.Count));

    private void EndGesture()
    {
        _pressAt = null;
        _dragging = false;
        _windowing = false;
        _grip = null;
        _reshaped = null;
        DragOffset = Point2.Origin;
        DragRefused = false;
        Window = null;
        SnapMark = null;
    }

    private static string Count(string step, int count) => DrawingStrings.Format(step, count.ToString(CultureInfo.InvariantCulture));

    private void Raise() => Changed?.Invoke(this, EventArgs.Empty);
}
