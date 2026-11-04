// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Frozen;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// The default tool (SE-01...SE-05). A click selects the topmost item: alone, added with Shift, toggled with Ctrl. A drag
/// from empty paper selects by window (left to right: what is fully inside) or crossing (right to left: what it touches).
/// A drag from an item moves the selection, as one step: to the grid by what was grabbed, freely with Alt, along one axis
/// with Shift or ORTHO. See the table in docs/ui/schematic/items/selection-editing.md.
/// </summary>
public sealed class SelectTool : ITool
{
    private const double HitTestRadiusMm = 0.5;
    private const double HitTestRadiusPixels = 4;

    /// <summary>A thin symbol body (a contact) is hit across at least this much (SY-04).</summary>
    private const double MinBodyHitMm = 3;

    /// <summary>A press that travels less than this on screen is a click, not a drag (SE-03).</summary>
    private const double DragThresholdPixels = 4;

    private Gesture _gesture;
    private Point2 _start;
    private ToolModifiers _pressed;
    private RenderItem? _hit;

    /// <summary>The tag or second line being dragged (SY-12).</summary>
    private SymbolTextRenderItem? _draggedText;

    private IReadOnlySet<EntityRef> _moving = FrozenSet<EntityRef>.Empty;
    private Point2 _grabbed;
    private Point2 _delta;

    private WireTool? _wire;

    private enum Gesture
    {
        None,
        Pressed,
        Text,
        Box,
        Move,
        Wire,
    }

    /// <summary>Makes the tool a drag from a free pin draws with (WR-07); null: such a drag moves the symbol.</summary>
    public Func<WireTool>? NewWireTool { get; init; }

    /// <summary>ORTHO (F8): a drag is constrained to its dominant axis, as with Shift held (SE-05).</summary>
    public bool Ortho { get; set; }

    /// <summary>A press has not been released yet, so Esc ends that and leaves the selection alone.</summary>
    public bool IsInGesture => _gesture != Gesture.None;

    /// <summary>How far a release would move the selection; null when it is not being dragged.</summary>
    public Point2? MoveDelta => _gesture == Gesture.Move ? _delta : null;

    /// <summary>The press became a wire from a free pin (WR-07).</summary>
    public bool IsDrawingWire => _gesture == Gesture.Wire;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = worldPoint;
        _pressed = context.Modifiers;
        _draggedText = DraggableTextAt(context, worldPoint);
        _hit = HitTest(context.Scene, worldPoint, context.State.Viewport.Zoom);
        _gesture = _draggedText is null ? Gesture.Pressed : Gesture.Text;
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        switch (_gesture)
        {
            case Gesture.Pressed when HasTravelled(context, worldPoint):
                Begin(context, worldPoint);
                break;
            case Gesture.Text when _draggedText is { } text:
                context.State.ToolPreview = TextOutline(text, worldPoint.X - _start.X, worldPoint.Y - _start.Y);
                break;
            case Gesture.Box:
                context.State.ShowSelectionBox(_start, worldPoint);
                break;
            case Gesture.Move:
                ShowMove(context, worldPoint);
                break;
            case Gesture.Wire:
                _wire!.PointerMove(context, worldPoint);
                break;
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_gesture == Gesture.Pressed && HasTravelled(context, worldPoint))
        {
            Begin(context, worldPoint); // a fast drag can reach the release with no move in between
        }

        switch (_gesture)
        {
            case Gesture.Pressed:
                Click(context, _hit?.Owner);
                break;
            case Gesture.Text when _draggedText is { } text:
                if (HasTravelled(context, worldPoint))
                {
                    MoveText(context, text, worldPoint.X - _start.X, worldPoint.Y - _start.Y);
                }
                else
                {
                    Click(context, text.Owner);
                }

                break;
            case Gesture.Box:
                SelectBox(context, worldPoint);
                break;
            case Gesture.Move:
                ShowMove(context, worldPoint);
                if (_delta.X != 0 || _delta.Y != 0)
                {
                    context.Commands.Add(new MoveSheetItems(context.SheetId, ValueList.From(_moving), _delta));
                }

                break;
            case Gesture.Wire when PinHitTest.Nearest(context, worldPoint) is not null:
                _wire!.PointerDown(context, worldPoint); // on another pin it ends; on its own pin it stays, and Cancel below drops it
                break;
        }

        Cancel(context);
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _gesture = Gesture.None;
        _hit = null;
        _draggedText = null;
        _moving = FrozenSet<EntityRef>.Empty;
        if (_wire is not null)
        {
            _wire.Cancel(context);
            _wire = null;
            context.State.EmphasizeFreePins = false;
        }

        context.State.ToolPreview = null;
        context.State.Moving = null;
    }

    private bool HasTravelled(ToolContext context, Point2 point) =>
        Math.Max(Math.Abs(point.X - _start.X), Math.Abs(point.Y - _start.Y)) * context.State.Viewport.Zoom >= DragThresholdPixels;

    /// <summary>The press became a drag: a new wire from a free pin, the selection when an item that can take it along was grabbed, else a selection box.</summary>
    private void Begin(ToolContext context, Point2 point)
    {
        // The press is on the pin's symbol too: paper or another item beside a pin stays a window or a move.
        if (NewWireTool is { } newWire && PinHitTest.Nearest(context, _start) is { Connected: false } pin && _hit?.Owner == EntityRef.Of(pin.Symbol))
        {
            _wire = newWire();
            _wire.PointerDown(context, _start);
            _wire.PointerMove(context, point);
            context.State.EmphasizeFreePins = true;
            _gesture = Gesture.Wire;
            return;
        }

        // A symbol's text is picked from beside it, and even when too small to be drawn: a drag from there is a box, unless it began on the symbol itself.
        if (_hit is { } hit && (hit is not SymbolTextRenderItem || IsOnOwnSymbol(context, hit)) && context.Document.Sheets.TryGetValue(context.SheetId, out var sheet))
        {
            var state = context.State;
            var held = state.Selected.Contains(hit.Owner);
            if (held || SheetMove.IsMovable(hit.Owner))
            {
                var keeps = held || (_pressed & (ToolModifiers.Shift | ToolModifiers.Ctrl)) != 0;
                var selection = keeps ? [.. state.Selected, hit.Owner] : new HashSet<EntityRef> { hit.Owner };
                var moving = SheetMove.Targets(sheet, selection);
                if (moving.Count > 0)
                {
                    if (!state.Selected.SetEquals(selection))
                    {
                        state.ReplaceSelection(selection);
                    }

                    _moving = moving;
                    _grabbed = GrabbedPoint(context, sheet, hit);
                    _gesture = Gesture.Move;
                    ShowMove(context, point);
                    return;
                }
            }
        }

        _gesture = Gesture.Box;
        context.State.ShowSelectionBox(_start, point);
    }

    private bool IsOnOwnSymbol(ToolContext context, RenderItem text) =>
        context.Scene.Index.Query(new Rect2(_start.X, _start.Y, _start.X, _start.Y))
            .Any(item => item is SymbolRefRenderItem && item.Owner == text.Owner && item.Bounds.Contains(_start));

    /// <summary>What lands on the grid: the pin under the press, else the insertion point of what was pressed.</summary>
    private Point2 GrabbedPoint(ToolContext context, Sheet sheet, RenderItem hit)
    {
        if (PinHitTest.Nearest(context, _start) is { } pin && _moving.Contains(EntityRef.Of(pin.Symbol)))
        {
            return pin.Position;
        }

        if (hit is OffSheetMarkerRenderItem marker)
        {
            return marker.Position;
        }

        var owner = hit.Owner;
        return owner.Kind switch
        {
            EntityKind.Symbol when sheet.Symbols.TryGetValue(new SymbolInstanceId(owner.Id), out var symbol) => symbol.Position,
            EntityKind.Label when sheet.Labels.TryGetValue(new SignalLabelId(owner.Id), out var label) => label.Position,
            EntityKind.Text when sheet.Texts.TryGetValue(new TextNoteId(owner.Id), out var text) => text.Position,
            _ => _start,
        };
    }

    private void ShowMove(ToolContext context, Point2 point)
    {
        var delta = new Point2(point.X - _start.X, point.Y - _start.Y);
        if (!context.Modifiers.HasFlag(ToolModifiers.Alt)
            && context.SnapToGrid?.Invoke(new Point2(_grabbed.X + delta.X, _grabbed.Y + delta.Y)) is { } snapped)
        {
            delta = new Point2(snapped.X - _grabbed.X, snapped.Y - _grabbed.Y);
        }

        if (Ortho || context.Modifiers.HasFlag(ToolModifiers.Shift))
        {
            delta = Math.Abs(delta.X) >= Math.Abs(delta.Y) ? new Point2(delta.X, 0) : new Point2(0, delta.Y);
        }

        _delta = delta;
        if (context.Document.Sheets.TryGetValue(context.SheetId, out var sheet))
        {
            context.State.Moving = SheetMove.Preview(context.Scene, sheet, _moving, delta);
        }
    }

    private void Click(ToolContext context, EntityRef? hit)
    {
        var state = context.State;
        if (hit is not { } owner)
        {
            if ((_pressed & (ToolModifiers.Shift | ToolModifiers.Ctrl)) == 0)
            {
                state.ReplaceSelection([]);
            }

            return;
        }

        var selection = _pressed.HasFlag(ToolModifiers.Shift) || _pressed.HasFlag(ToolModifiers.Ctrl) ? state.Selected.ToHashSet() : [];
        if (_pressed.HasFlag(ToolModifiers.Ctrl) && selection.Contains(owner))
        {
            selection.Remove(owner);
        }
        else
        {
            selection.Add(owner);
        }

        state.ReplaceSelection(selection);
    }

    private void SelectBox(ToolContext context, Point2 end)
    {
        var owners = OwnersInBox(context, end);
        var state = context.State;
        if (_pressed.HasFlag(ToolModifiers.Ctrl))
        {
            owners.SymmetricExceptWith(state.Selected);
        }
        else if (_pressed.HasFlag(ToolModifiers.Shift))
        {
            owners.UnionWith(state.Selected);
        }

        state.ReplaceSelection(owners);
    }

    private HashSet<EntityRef> OwnersInBox(ToolContext context, Point2 end)
    {
        var rect = Rect2.FromCorners(_start, end);
        var touchedOwners = context.Scene.Index.Query(rect).Select(i => i.Owner).Distinct();
        if (end.X < _start.X)
        {
            return touchedOwners.ToHashSet();
        }

        // Window-select is an all-or-nothing entity test: union every item owned by a touched
        // entity (not just the ones the query happened to return) before checking containment,
        // otherwise a single small item (e.g. a pin marker) inside the rect could select an
        // entity whose other geometry (e.g. its symbol box) sticks out of it.
        var touchedSet = touchedOwners.ToHashSet();
        var boundsByOwner = new Dictionary<EntityRef, Rect2>();
        foreach (var item in context.Scene.Items)
        {
            // A symbol is inside a window by its drawing: its texts and contact image may stick out of it (SY-12, SY-16).
            if (!touchedSet.Contains(item.Owner) || item is SymbolTextRenderItem or CrossReferenceRenderItem)
            {
                continue;
            }

            boundsByOwner[item.Owner] = boundsByOwner.TryGetValue(item.Owner, out var existing) ? existing.Union(item.Bounds) : item.Bounds;
        }

        return touchedSet
            .Where(o => boundsByOwner.TryGetValue(o, out var bounds)
                && rect.MinX <= bounds.MinX && bounds.MaxX <= rect.MaxX
                && rect.MinY <= bounds.MinY && bounds.MaxY <= rect.MaxY)
            .ToHashSet();
    }

    /// <summary>The tag or second line a press on it would drag. Only a text that is drawn, under the pointer itself: the
    /// pick radius is for clicks, and a drag starting beside a text, or on one too small to show, is a selection window.</summary>
    private static SymbolTextRenderItem? DraggableTextAt(ToolContext context, Point2 point)
    {
        var zoom = context.State.Viewport.Zoom;
        return HitTest(context.Scene, point, zoom) is SymbolTextRenderItem { Kind: not SymbolTextKind.PinNumber } text
               && text.Bounds.Contains(point)
               && text.HeightMm * zoom >= RenderOptions.Default.MinTextPixelHeight
            ? text
            : null;
    }

    private static List<Point2> TextOutline(SymbolTextRenderItem text, double dx, double dy)
    {
        var b = text.Bounds;
        return
        [
            new Point2(b.MinX + dx, b.MinY + dy), new Point2(b.MaxX + dx, b.MinY + dy), new Point2(b.MaxX + dx, b.MaxY + dy),
            new Point2(b.MinX + dx, b.MaxY + dy), new Point2(b.MinX + dx, b.MinY + dy),
        ];
    }

    private static void MoveText(ToolContext context, SymbolTextRenderItem text, double dx, double dy)
    {
        var id = new SymbolInstanceId(text.Owner.Id);
        if (!context.Document.Sheets.TryGetValue(context.SheetId, out var sheet) || !sheet.Symbols.TryGetValue(id, out var symbol))
        {
            return;
        }

        var key = text.Kind == SymbolTextKind.Tag ? SymbolTexts.TagOffsetKey : SymbolTexts.SecondOffsetKey;
        var offset = SymbolTexts.OffsetOf(symbol, key);
        context.Commands.Add(new SetExtensionData(EntityRef.Of(id), key, SymbolTexts.OffsetJson(new Point2(offset.X + dx, offset.Y + dy))));
    }

    /// <summary>The item a click at <paramref name="point"/> picks: the smallest-bounds item within the 0.5 mm pick
    /// radius, or null. A wire must be near its own line: the bounds of one with a corner are mostly empty paper. A thin
    /// symbol's wider hit area (SY-04) only counts where nothing is hit directly: it never takes a click from a neighbour.</summary>
    /// <param name="scene">What is drawn.</param>
    /// <param name="point">Where the pointer is.</param>
    /// <param name="zoom">The view's zoom: the reach is at least <see cref="HitTestRadiusPixels"/> on screen, or a wire takes a
    /// 1 px aim when the whole page is in view.</param>
    public static RenderItem? HitTest(Scene scene, Point2 point, double zoom)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var radius = Math.Max(HitTestRadiusMm, HitTestRadiusPixels / zoom);
        var probe = new Rect2(point.X - radius, point.Y - radius, point.X + radius, point.Y + radius);
        var reach = radius + (MinBodyHitMm / 2);
        RenderItem? best = null;
        var bestArea = double.PositiveInfinity;
        RenderItem? nearThin = null;
        var nearThinArea = double.PositiveInfinity;
        foreach (var item in scene.Index.Query(new Rect2(point.X - reach, point.Y - reach, point.X + reach, point.Y + reach)))
        {
            var area = item.Bounds.Width * item.Bounds.Height;
            if (!item.Bounds.Intersects(probe))
            {
                if (item is SymbolRefRenderItem && area < nearThinArea && AtLeast(item.Bounds, MinBodyHitMm).Intersects(probe))
                {
                    nearThinArea = area;
                    nearThin = item;
                }

                continue;
            }

            if (area < bestArea && (item is not WireRenderItem wire || IsNearLine(wire, point, radius)))
            {
                bestArea = area;
                best = item;
            }
        }

        return best ?? nearThin;
    }

    private static Rect2 AtLeast(Rect2 bounds, double size)
    {
        var growX = Math.Max(0, size - bounds.Width) / 2;
        var growY = Math.Max(0, size - bounds.Height) / 2;
        return new Rect2(bounds.MinX - growX, bounds.MinY - growY, bounds.MaxX + growX, bounds.MaxY + growY);
    }

    private static bool IsNearLine(WireRenderItem wire, Point2 point, double radius)
    {
        for (var i = 0; i < wire.Points.Count - 1; i++)
        {
            var onSegment = WireHitTest.ClosestPointOnSegment(point, wire.Points[i], wire.Points[i + 1]);
            var dx = point.X - onSegment.X;
            var dy = point.Y - onSegment.Y;
            if (dx * dx + dy * dy <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }
}
