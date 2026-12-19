// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Frozen;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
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
    private WireHandle _handle;
    private ShapeHandle _shapeHandle;
    private IReadOnlyList<Point2>? _reshaped;

    private enum Gesture
    {
        None,
        Pressed,
        Text,
        Box,
        Move,
        Wire,
        Segment,
        WireEnd,
        WireLabel,
        ShapeGrip,
    }

    /// <summary>Makes the tool a drag from a free pin draws with (WR-07); null: such a drag moves the symbol.</summary>
    public Func<WireTool>? NewWireTool { get; init; }

    /// <summary>The pointer is over a grip of a selected wire or a wire's number, or holds one: the cursor says it can be dragged.</summary>
    public bool IsOverHandle { get; private set; }

    /// <summary>ORTHO (F8): a drag is constrained to its dominant axis, as with Shift held (SE-05).</summary>
    public bool Ortho { get; set; }

    /// <summary>A press has not been released yet, so Esc ends that and leaves the selection alone.</summary>
    public bool IsInGesture => _gesture != Gesture.None;

    /// <summary>How far a release would move the selection; null when it is not being dragged.</summary>
    public Point2? MoveDelta => _gesture == Gesture.Move ? _delta : null;

    /// <summary>A segment grip is held: it snaps to the grid by itself, so no snap marker follows the pointer.</summary>
    public bool IsDraggingSegment => _gesture == Gesture.Segment;

    /// <summary>The press became a wire from a free pin (WR-07).</summary>
    public bool IsDrawingWire => _gesture == Gesture.Wire;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = worldPoint;
        _pressed = context.Modifiers;
        if ((context.Modifiers & (ToolModifiers.Shift | ToolModifiers.Ctrl)) == 0 && WireHandles.At(context.Scene, context.State.Selected, worldPoint, context.State.Viewport.Zoom) is { } handle)
        {
            _handle = handle;
            _reshaped = null;
            _gesture = handle.IsEnd ? Gesture.WireEnd : Gesture.Segment;
            return;
        }

        // CR-32: a corner or point of a selected shape resizes or reshapes it.
        if ((context.Modifiers & (ToolModifiers.Shift | ToolModifiers.Ctrl)) == 0 && ShapeHandles.At(context.Scene, context.State.Selected, worldPoint, context.State.Viewport.Zoom) is { } grip)
        {
            _shapeHandle = grip;
            _gesture = Gesture.ShapeGrip;
            return;
        }

        _draggedText = DraggableTextAt(context, worldPoint);
        _hit = HitTest(context.Scene, worldPoint, context.State.Viewport.Zoom, context.State.IsSelectable);
        if (_draggedText is not null)
        {
            _gesture = Gesture.Text;
        }
        else if (DraggableLabelAt(context, worldPoint) is { } label)
        {
            _hit = label;
            _gesture = Gesture.WireLabel;
        }
        else
        {
            _gesture = Gesture.Pressed;
        }
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        IsOverHandle = _gesture is Gesture.Segment or Gesture.WireEnd or Gesture.WireLabel or Gesture.ShapeGrip
            || (_gesture == Gesture.None && (WireHandles.At(context.Scene, context.State.Selected, worldPoint, context.State.Viewport.Zoom) is not null
                || ShapeHandles.At(context.Scene, context.State.Selected, worldPoint, context.State.Viewport.Zoom) is not null
                || DraggableLabelAt(context, worldPoint) is not null));
        switch (_gesture)
        {
            case Gesture.Segment when IsGripDragged(context, worldPoint):
                ShowSegment(context, worldPoint);
                break;
            case Gesture.WireLabel when _hit is WireLabelRenderItem label && HasTravelled(context, worldPoint) && WireOf(context, label) is { } line:
                context.State.Moving = new MoveGhost([], [], [WireLabels.Place(line.Points, OffsetTo(line, worldPoint), label.Text, label.HeightMm).Bounds]);
                break;
            case Gesture.WireEnd when IsGripDragged(context, worldPoint):
                ShowEnd(context, worldPoint);
                break;
            case Gesture.ShapeGrip when HasTravelled(context, worldPoint):
                context.State.ToolPreview = ShapeHandles.Outline(Reshaped(context, worldPoint) ?? _shapeHandle.Shape.Graphic.Primitive);
                break;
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
                    if (context.State.Selected.Contains(text.Owner))
                    {
                        context.State.PickedText = new TextPick(text.Owner, text.Field); // CR-22: R turns it, a double click formats it
                    }
                }

                break;
            case Gesture.Box:
                SelectBox(context, worldPoint);
                break;
            case Gesture.Move:
                ShowMove(context, worldPoint);
                if (_delta.X != 0 || _delta.Y != 0)
                {
                    SheetMove.Emit(context, _moving, _delta);
                }

                break;
            case Gesture.Segment or Gesture.WireEnd when !IsGripDragged(context, worldPoint):
                // A click, not a drag: what is under it is picked as usual. A grip reaches further than a click does, so beside the wire the selection stays.
                if (HitTest(context.Scene, worldPoint, context.State.Viewport.Zoom, context.State.IsSelectable) is { } clicked)
                {
                    Click(context, clicked.Owner);
                }

                break;
            case Gesture.Segment:
                ShowSegment(context, worldPoint);
                if (_reshaped is { } path && !path.SequenceEqual(_handle.Wire.Points) && _handle.Wire.Graphic is { } graphic)
                {
                    context.Commands.Add(new SetWireRouting(context.SheetId, [graphic], WireRouting.Manual, ValueList.From(path.Skip(1).Take(path.Count - 2))));
                }

                break;
            case Gesture.WireEnd:
                Reconnect(context, worldPoint);
                break;
            case Gesture.ShapeGrip when !HasTravelled(context, worldPoint):
                Click(context, _shapeHandle.Shape.Owner);
                break;
            case Gesture.ShapeGrip when Reshaped(context, worldPoint) is { } reshaped:
                context.Commands.Add(new UpdateSheetGraphic(context.SheetId, _shapeHandle.Shape.Graphic with { Primitive = reshaped }));
                break;
            case Gesture.WireLabel when _hit is WireLabelRenderItem label:
                if (!HasTravelled(context, worldPoint))
                {
                    Click(context, label.Owner);
                }
                else if (WireOf(context, label) is { } line)
                {
                    context.Commands.Add(new SetExtensionData(EntityRef.Of(label.Graphic), WireTexts.LabelOffsetKey, WireTexts.LabelOffsetJson(OffsetTo(line, worldPoint))));
                }

                break;
            case Gesture.Wire when PinHitTest.Nearest(context, worldPoint) is not null:
                _wire!.PointerDown(context, worldPoint); // on another pin it ends; on its own pin it stays, and Cancel below drops it
                break;
        }

        Cancel(context);
    }

    /// <summary>CR-32: the shape with the held grip at the pointer (on the grid or a snap point, as the drawing tools are).</summary>
    private Primitive? Reshaped(ToolContext context, Point2 worldPoint)
    {
        var to = context.State.Snap?.WorldPoint ?? context.SnapToGrid?.Invoke(worldPoint) ?? worldPoint;
        return ShapeHandles.Moved(_shapeHandle.Shape.Graphic.Primitive, _shapeHandle.Index, to);
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _gesture = Gesture.None;
        _hit = null;
        _draggedText = null;
        _moving = FrozenSet<EntityRef>.Empty;
        IsOverHandle = false;
        if (_wire is not null)
        {
            _wire.Cancel(context);
            _wire = null;
            context.State.EmphasizeFreePins = false;
        }

        context.State.ToolPreview = null;
        context.State.Moving = null;
    }

    /// <summary>WR-10: the segment across itself, to the grid unless Alt is held. A place that would break the path is not taken: the last good one stays.</summary>
    private void ShowSegment(ToolContext context, Point2 point)
    {
        var target = !context.Modifiers.HasFlag(ToolModifiers.Alt) && context.SnapToGrid?.Invoke(point) is { } snapped ? snapped : point;
        if (ManualProfile.MoveSegment(_handle.Wire.Points, _handle.Segment, target) is { } path)
        {
            _reshaped = path;
        }

        context.State.Moving = _reshaped is null ? null : new MoveGhost([], [_reshaped], []);
    }

    /// <summary>WR-11: the end under the pointer, routed to the pin there or as if the pointer were one.</summary>
    private void ShowEnd(ToolContext context, Point2 point)
    {
        var wire = _handle.Wire;
        var (fixedEnd, leaving) = _handle.IsFirstEnd ? (wire.Points[^1], wire.EndLeaving) : (wire.Points[0], wire.StartLeaving);
        var pin = PinHitTest.Nearest(context, point);
        var target = pin?.Position ?? context.State.Snap?.WorldPoint ?? point;
        var targetLeaving = pin?.Leaving ?? WireRouter.Toward(target, fixedEnd);
        _reshaped = (pin is { } hit && GrabbedGraphic(context) is { Routing: WireRouting.Manual } ? KeptShape(hit) : null)
            ?? Rerouted(context, WirePreview.Routed(fixedEnd, leaving, target, targetLeaving), pin is not null);
        context.State.Moving = new MoveGhost([], [_reshaped], []);
    }

    /// <summary>Over a pin the path the wire will have there (CR-47); anywhere else the plain route to the pointer.</summary>
    private IReadOnlyList<Point2> Rerouted(ToolContext context, SpreadWire routed, bool isOnPin) =>
        isOnPin && context.Document.Settings.Drawing.KeepWiresApart
        && GrabbedGraphic(context) is { } graphic && context.Document.Sheets.TryGetValue(context.SheetId, out var sheet)
            ? WirePreview.Changed(context.Scene, sheet, new Dictionary<WireGraphicId, SpreadWire> { [graphic.Id] = routed }, shift: null)[graphic.Id]
            : routed.Points;

    private WireGraphic? GrabbedGraphic(ToolContext context) =>
        _handle.Wire.Graphic is { } id && context.Document.Sheets.TryGetValue(context.SheetId, out var sheet) && sheet.WireGraphics.TryGetValue(id, out var graphic)
            ? graphic
            : null;

    /// <summary>A Manual wire's shape with the grabbed end on <paramref name="pin"/>; null when the pin faces another way, so the stub would enter it from behind, or the shape cannot be kept.</summary>
    private IReadOnlyList<Point2>? KeptShape(PinHit pin)
    {
        var wire = _handle.Wire;
        if (pin.Leaving != (_handle.IsFirstEnd ? wire.StartLeaving : wire.EndLeaving))
        {
            return null;
        }

        var points = wire.Points;
        return ManualProfile.Follow(points, _handle.IsFirstEnd ? pin.Position : points[0], _handle.IsFirstEnd ? points[^1] : pin.Position);
    }

    /// <summary>A release on another pin moves the end there: the wire, and its drawing. Anywhere else it snaps back.</summary>
    private void Reconnect(ToolContext context, Point2 point)
    {
        if (PinHitTest.Nearest(context, point) is not { } pin
            || GrabbedGraphic(context) is not { } graphic
            || !context.Document.Sheets.TryGetValue(context.SheetId, out var sheet)
            || !context.Document.Wires.TryGetValue(graphic.WireId, out var wire)
            || (_handle.IsFirstEnd ? graphic.Start : graphic.End) is not PinGraphicAnchor old
            || !sheet.Symbols.TryGetValue(old.Symbol, out var symbol))
        {
            return;
        }

        var oldPin = new PinRef(symbol.DeviceId, old.Pin.Port, old.Pin.Pin);
        if (pin.DevicePin == oldPin)
        {
            return;
        }

        var end = wire.A == oldPin ? WireEnd.A : WireEnd.B;
        var anchor = new PinGraphicAnchor(pin.Symbol, pin.Pin);
        var manual = graphic.Routing == WireRouting.Manual;
        var profile = manual ? KeptShape(pin) : null;
        if (manual && profile is null)
        {
            context.WiresWentAuto++;
        }

        var updated = graphic with
        {
            Start = _handle.IsFirstEnd ? anchor : graphic.Start,
            End = _handle.IsFirstEnd ? graphic.End : anchor,
            Routing = profile is null ? WireRouting.Auto : WireRouting.Manual,
            Vertices = profile is null ? [] : ValueList.From(profile.Skip(1).Take(profile.Count - 2)),
        };
        context.Commands.Add(new Transaction("Reconnect wire",
        [
            new ReconnectWireEnd(wire.Id, end, pin.DevicePin),
            new AddWireGraphic(context.SheetId, updated),
        ]));
    }

    /// <summary>Once dragged a grip stays dragged, even back within the threshold of where it was pressed.</summary>
    private bool IsGripDragged(ToolContext context, Point2 point) => _reshaped is not null || HasTravelled(context, point);

    private static WireRenderItem? WireOf(ToolContext context, WireLabelRenderItem label) =>
        context.Scene.ItemsOf(label.Owner).OfType<WireRenderItem>().FirstOrDefault(w => w.Graphic == label.Graphic);

    private static double OffsetTo(WireRenderItem wire, Point2 point) =>
        WireLabels.DistanceAlong(wire.Points, point) - WireLabels.DefaultDistance(wire.Points);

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
            EntityKind.SheetGraphic when sheet.Graphics.TryGetValue(new SheetGraphicId(owner.Id), out var g) => GraphicOrigin(g.Primitive),
            _ => _start,
        };
    }

    private static Point2 GraphicOrigin(Primitive primitive) => primitive switch
    {
        LinePrimitive l => l.From,
        PolylinePrimitive pl when pl.Points.Count > 0 => pl.Points[0],
        ArcPrimitive a => a.Center,
        CirclePrimitive c => c.Center,
        RectanglePrimitive r => r.Corner1,
        EllipsePrimitive e => e.Center,
        TextPrimitive t => t.Position,
        _ => Point2.Origin,
    };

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
            context.State.Moving = SheetMove.Preview(context.Scene, sheet, _moving, delta, context.Document.Settings.Drawing.KeepWiresApart);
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
        owners.RemoveWhere(o => !context.State.IsSelectable(o)); // SR-HOME-08
        if (context.Document.Sheets.TryGetValue(context.SheetId, out var sheet))
        {
            // SE-16: a locked symbol is taken by a click only.
            owners.RemoveWhere(o => o.Kind == EntityKind.Symbol && sheet.Symbols.TryGetValue(new SymbolInstanceId(o.Id), out var symbol) && SymbolLock.IsLocked(symbol));
        }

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
            if (!touchedSet.Contains(item.Owner) || item is SymbolTextRenderItem or CrossReferenceRenderItem or WireLabelRenderItem)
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

    /// <summary>The symbol text a press on it would drag (CR-19: any of them, a pin's number and name too). Only a text that
    /// is drawn, under the pointer itself: the pick radius is for clicks, and a drag starting beside a text, or on one too small
    /// to show, is a selection window. A press on the pin itself picks the pin (a wire from it).</summary>
    private static SymbolTextRenderItem? DraggableTextAt(ToolContext context, Point2 point) =>
        DraggableTextAt(context.Scene, point, context.State.Viewport.Zoom, context.State.IsSelectable);

    /// <summary>The symbol text a press at <paramref name="point"/> would drag: one that is drawn, under the pointer itself. The
    /// page shows its box while the pointer is over it, so the user sees what a press takes before pressing.</summary>
    public static SymbolTextRenderItem? DraggableTextAt(Scene scene, Point2 point, double zoom, Func<EntityRef, bool>? selectable = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return DraggableText(HitTest(scene, point, zoom, selectable), point, zoom);
    }

    /// <summary>The symbol text a press would drag, from what <see cref="HitTest"/> picked at <paramref name="point"/> - for a caller
    /// that already has that pick (the page's hover: one hit test per pointer move).</summary>
    public static SymbolTextRenderItem? DraggableText(RenderItem? hit, Point2 point, double zoom) =>
        hit is SymbolTextRenderItem { Field.Length: > 0 } text
        && text.Bounds.Contains(point)
        && text.HeightMm * zoom >= RenderOptions.Default.MinTextPixelHeight
            ? text
            : null;

    /// <summary>The wire's number a press on it would drag: only one that is drawn, under the pointer itself. It is looked up by
    /// itself because a straight wire has no area, so its line wins the pick over its own number; any other item picked keeps the press.</summary>
    private static WireLabelRenderItem? DraggableLabelAt(ToolContext context, Point2 point)
    {
        var zoom = context.State.Viewport.Zoom;
        var label = context.Scene.Index.Query(new Rect2(point.X, point.Y, point.X, point.Y))
            .OfType<WireLabelRenderItem>()
            .FirstOrDefault(l => l.Bounds.Contains(point) && IsDrawn(l, zoom));
        return label is not null && HitTest(context.Scene, point, zoom, context.State.IsSelectable)?.Owner == label.Owner ? label : null;
    }

    private static bool IsDrawn(WireLabelRenderItem label, double zoom) => label.HeightMm * zoom >= RenderOptions.Default.MinTextPixelHeight;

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

        // Where its centre lands, kept in the symbol's own drawing: turned or mirrored later, the symbol takes it along.
        var own = symbol.Texts.GetValueOrDefault(text.Field) ?? new SymbolText();
        var centre = text.Bounds.Centre + new Point2(dx, dy);
        context.Commands.Add(new SetSymbolText(context.SheetId, id, text.Field, own with { At = symbol.ToSymbol(centre) }));
    }

    /// <summary>The item a click at <paramref name="point"/> picks: the smallest-bounds item within the 0.5 mm pick
    /// radius, or null. A wire must be near its own line: the bounds of one with a corner are mostly empty paper. A thin
    /// symbol's wider hit area (SY-04) only counts where nothing is hit directly: it never takes a click from a neighbour.
    /// A wire's number too small to be drawn picks nothing: there is only paper to see beside its wire.</summary>
    /// <param name="scene">What is drawn.</param>
    /// <param name="point">Where the pointer is.</param>
    /// <param name="zoom">The view's zoom: the reach is at least <see cref="HitTestRadiusPixels"/> on screen, or a wire takes a
    /// 1 px aim when the whole page is in view.</param>
    /// <param name="selectable">The selection filter (<see cref="InteractionState.IsSelectable"/>); null = every owner.</param>
    public static RenderItem? HitTest(Scene scene, Point2 point, double zoom, Func<EntityRef, bool>? selectable = null)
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
            if ((item is WireLabelRenderItem label && !IsDrawn(label, zoom)) || (selectable is not null && !selectable(item.Owner)))
            {
                continue;
            }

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

            if (item is SheetGraphicRenderItem shape && !ShapeHandles.IsPickedInside(shape) && !ShapeHandles.IsNearOutline(shape, point, radius))
            {
                continue; // CR-32: a frame round a group is picked on its edge, not by every click inside it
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
