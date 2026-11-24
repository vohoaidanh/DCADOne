// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The canvas gestures of the component editor (CE-10…CE-15): press, move and release in world millimetres, the keys
/// (R, M, Del, nudges, the one-key tools), the select tool's click / window / crossing / drag and the connection modes.
/// </summary>
public sealed partial class PartEditorViewModel
{
    /// <summary>A press on the canvas (left button). Two clicks finish a polyline.</summary>
    public void PointerPressed(Point2 at, ToolModifiers modifiers, int clickCount, double tolerance)
    {
        if (CurrentFunction is not { } function)
        {
            return;
        }

        if (_tool is { } tool)
        {
            Finish(clickCount >= 2 ? tool.Key(ToolKey.Enter) : tool.Press(at, modifiers));
            ShowPreview();
            return;
        }

        if (_mode is { } mode)
        {
            PressMode(mode, function, at, tolerance);
            return;
        }

        var hit = ComponentScene.HitTest(Scene, at, tolerance);
        var items = hit is { } item ? ComponentItems.ToItems([item]) : SymbolItems.None;
        if (items.IsEmpty)
        {
            if (!modifiers.HasFlag(ToolModifiers.Shift) && !modifiers.HasFlag(ToolModifiers.Ctrl))
            {
                Select(EditorSelection.Function(function.Role));
            }

            _boxStart = at;
            return;
        }

        var held = SelectedItems;
        var next = modifiers.HasFlag(ToolModifiers.Ctrl) ? Toggle(held, items)
            : modifiers.HasFlag(ToolModifiers.Shift) ? Union(held, items)
            : Contains(held, items) ? held : items;
        SelectItems(function, next);
        if (Contains(next, items) && CanDraw)
        {
            _pressAt = at;
            _dragItems = next;
            _dragMoved = false;
        }
    }

    public void PointerMoved(Point2 at, ToolModifiers modifiers)
    {
        if (_tool is { } tool)
        {
            tool.Hover(at, modifiers);
            ShowPreview();
            return;
        }

        if (_mode is { } mode)
        {
            HoverMode(mode, at);
            return;
        }

        if (_pressAt is { } press && CurrentFunction?.Symbol is { } symbol)
        {
            var delta = DragDelta(press, at, modifiers);
            _dragMoved |= delta != Point2.Origin;
            var preview = SymbolEdits.Move(symbol, _dragItems, delta).Apply(Session.State);
            var moved = ComponentFunctions.Of(preview, _lookup).FirstOrDefault(f => f.Role == CurrentFunction.Role);
            Scene = ComponentScene.Build(moved, preview.Part, ShowSymbolPins);
            return;
        }

        if (_boxStart is { } start)
        {
            Interaction.ShowSelectionBox(start, at);
        }
    }

    public void PointerReleased(Point2 at, ToolModifiers modifiers)
    {
        if (_pressAt is { } press && CurrentFunction is { Symbol: not null } function)
        {
            var delta = DragDelta(press, at, modifiers);
            var items = _dragItems;
            var moved = _dragMoved && delta != Point2.Origin;
            EndGesture();
            if (!moved || !ApplyDrawing((_, s) => SymbolEdits.Move(s, items, delta)))
            {
                Scene = ComponentScene.Build(function, Session.Draft, ShowSymbolPins); // the drag's preview goes
            }

            return;
        }

        if (_boxStart is { } start && CurrentFunction is { } current)
        {
            EndGesture();
            if (DrawTools.Distance(start, at) < 0.5)
            {
                return;
            }

            // CE-12: left to right takes what is inside the window, right to left what it crosses.
            var box = new Rect2(Math.Min(start.X, at.X), Math.Min(start.Y, at.Y), Math.Max(start.X, at.X), Math.Max(start.Y, at.Y));
            var crossing = at.X < start.X;
            var owners = Scene.Items.GroupBy(i => i.Owner)
                .Where(g => g.Select(i => i.Bounds).Aggregate((a, b) => a.Union(b)) is var b && (crossing ? box.Intersects(b) : Inside(box, b)))
                .Select(g => g.Key);
            var found = ComponentItems.ToItems(owners);
            SelectItems(current, modifiers.HasFlag(ToolModifiers.Shift) ? Union(SelectedItems, found) : found);
        }
    }

    /// <summary>A key on the canvas (CE-10, CE-11); true when the editor took it. Every letter is the editor's while its
    /// canvas has the focus, so a page's one-key command never runs here.</summary>
    public bool KeyPressed(string key, ToolModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(key);
        switch (key)
        {
            case "Enter":
                if (_tool is { IsBusy: true } busy)
                {
                    Finish(busy.Key(ToolKey.Enter));
                    ShowPreview();
                }
                else
                {
                    SetTool(_lastTool); // CR-05: Enter or Space repeats the last tool
                }

                return true;
            case "Space" when _mode is PinMode or PinRowMode:
                _pinOutward = PrimitiveGeometry.Turn(_pinOutward ?? Direction.Left);
                UpdatePrompt();
                return true;
            case "Space" when _mode is PropertyTextMode:
                _propertyIndex = (_propertyIndex + 1) % PropertyTextChoices.Count;
                UpdatePrompt();
                return true;
            case "Space" when (_tool is null || !_tool.IsBusy) && _mode is null:
                SetTool(_lastTool);
                return true;
            case "Back" when _tool is { IsBusy: true } drawing:
                drawing.Key(ToolKey.Backspace);
                ShowPreview();
                return true;
            case "Delete":
                return DeleteSelection();
            case "Left" or "Right" or "Up" or "Down":
                return Nudge(key, modifiers);
            case "CtrlA":
                if (CurrentFunction is { Symbol: { } all } f)
                {
                    SelectItems(f, SymbolItems.All(all));
                }

                return true;
        }

        if (key.Length != 1 || !char.IsAsciiLetter(key[0]))
        {
            return false;
        }

        var letter = char.ToUpperInvariant(key[0]);
        if (letter == 'C' && _tool is { Id: DrawTools.Polyline, IsBusy: true } polyline)
        {
            Finish(polyline.Key(ToolKey.Close));
            ShowPreview();
            return true;
        }

        switch (letter)
        {
            case 'V':
                SetTool(SelectTool);
                return true;
            case 'N':
                SetTool(modifiers.HasFlag(ToolModifiers.Shift) ? PinRowMode : PinMode);
                return true;
            case 'K':
                SetTool(PropertyTextMode);
                return true;
            case 'I':
                SetTool(LinkMode);
                return true;
            case 'R':
                ChangeSelection(SymbolEdits.Turn);
                return true;
            case 'M':
                ChangeSelection(SymbolEdits.Mirror);
                return true;
        }

        if (DrawTools.FromKey(letter) is { } toolId)
        {
            SetTool(toolId);
        }

        return true;
    }

    /// <summary>Esc (CE-11): a shape in progress goes; again, the tool goes; again, the drawing selection goes.</summary>
    public void Cancel()
    {
        if (_mode == LinkMode && _linkFrom is not null)
        {
            _linkFrom = null;
            UpdatePrompt();
            return;
        }

        if (_mode is not null)
        {
            SetTool(SelectTool);
            return;
        }

        if (_tool is { IsBusy: true } busy)
        {
            busy.Cancel();
            ShowPreview();
            UpdatePrompt();
            return;
        }

        if (_tool is not null)
        {
            SetTool(SelectTool);
            return;
        }

        EndGesture();
        if (CurrentFunction is { } function && Selection.Kind is SelectionKind.Drawing or SelectionKind.Pin)
        {
            Select(EditorSelection.Function(function.Role));
        }
        else if (Selection.Kind == SelectionKind.Function)
        {
            Select(EditorSelection.Component);
        }
    }

    private void Finish(ToolResult? result)
    {
        if (result is null || CurrentFunction is not { Symbol: not null })
        {
            UpdatePrompt();
            return;
        }

        if (result.Shape is { } shape)
        {
            ApplyDrawing((_, symbol) => SymbolEdits.Add(symbol, shape, result.ShapeName));
        }
        else if (result.TextAt is { } at)
        {
            _host.Ask("PARTTEXT", LibraryStrings.AskText, answer =>
            {
                if (!string.IsNullOrWhiteSpace(answer))
                {
                    ApplyDrawing((_, symbol) => SymbolEdits.Add(symbol, new TextPrimitive(at, answer.Trim(), 2.5), LibraryStrings.ShapeText));
                }

                return null;
            });
        }

        UpdatePrompt();
    }

    private void ChangeSelection(Func<LibrarySymbol, SymbolItems, IPartEdit> edit)
    {
        if (CanDraw && SelectedItems is { IsEmpty: false } items)
        {
            ApplyDrawing((_, symbol) => edit(symbol, items));
        }
    }

    private bool DeleteSelection()
    {
        if (!CanDraw || CurrentFunction is not { } function || SelectedItems is not { IsEmpty: false } items)
        {
            return false;
        }

        ApplyDrawing((f, symbol) => SymbolEdits.Delete(symbol, items, f.Role));
        Select(EditorSelection.Function(function.Role));
        return true;
    }

    /// <summary>Arrows move the selection one snap step (Alt: the fine step; a pin: the pin grid).</summary>
    private bool Nudge(string key, ToolModifiers modifiers)
    {
        if (!CanDraw || SelectedItems is not { IsEmpty: false } items)
        {
            return false;
        }

        var step = items.Pins.Count > 0 || items.Anchors.Count > 0 ? DrawSnap.PinStep : DrawSnap.Step(modifiers.HasFlag(ToolModifiers.Alt));
        var by = key switch
        {
            "Left" => new Point2(-step, 0),
            "Right" => new Point2(step, 0),
            "Up" => new Point2(0, step),
            _ => new Point2(0, -step),
        };
        ApplyDrawing((_, symbol) => SymbolEdits.Move(symbol, items, by));
        return true;
    }

    private void SelectItems(ComponentFunction function, SymbolItems items)
    {
        if (items.IsEmpty)
        {
            Select(EditorSelection.Function(function.Role));
            return;
        }

        // One connection point alone is its part pin (Properties show the pin, the table shows its row).
        if (items.Count == 1 && items.Pins.Count == 1 && function.PartPinOf(items.Pins.First()) is { } partPin)
        {
            Select(EditorSelection.OfPin(partPin, function.Role) with { Items = items });
            return;
        }

        Select(EditorSelection.Drawing(function.Role, items));
    }

    /// <summary>The snapped move of a drag: the pin grid when it holds a pin or a property text, else the graphics' step.</summary>
    private static Point2 DragDelta(Point2 from, Point2 to, ToolModifiers modifiers) =>
        DrawSnap.Snap(to - from, DrawSnap.Step(modifiers.HasFlag(ToolModifiers.Alt)));

    private void ShowPreview()
    {
        Interaction.ToolPreviews = _tool is { Preview.Count: > 0 } tool ? tool.Preview : null;
        UpdatePrompt();
    }

    private void UpdatePrompt() => Prompt = _tool?.Prompt ?? _mode switch
    {
        PinMode => LibraryStrings.Format(LibraryStrings.PromptPin, DirectionName(_pinOutward)),
        PinRowMode => LibraryStrings.Format(LibraryStrings.PromptPinRow, DirectionName(_pinOutward)),
        PropertyTextMode => LibraryStrings.Format(LibraryStrings.PromptPropertyText, PropertyName(PropertyTextChoices[_propertyIndex % PropertyTextChoices.Count])),
        LinkMode => _linkFrom is { } from ? LibraryStrings.Format(LibraryStrings.PromptLink2, from.Pin) : LibraryStrings.PromptLink1,
        _ => LibraryStrings.PromptSelect,
    };

    private void PressMode(string mode, ComponentFunction function, Point2 at, double tolerance)
    {
        var symbol = function.Symbol;
        var onGrid = DrawSnap.Snap(at, DrawSnap.PinStep);
        switch (mode)
        {
            case PinMode when symbol is not null:
                ApplyDrawing((f, s) => PinEdits.PlacePin(f.Role, s, onGrid, _pinOutward ?? PinEdits.OutwardAt(s, onGrid), PortForNewPins()));
                break;
            case PinRowMode when symbol is not null:
                var outward = _pinOutward ?? PinEdits.OutwardAt(symbol, onGrid);
                var port = PortForNewPins();
                _host.Ask("PINROW", LibraryStrings.AskPinCount, answer =>
                {
                    if (int.TryParse(answer.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) && count > 0
                        && CurrentFunction is { Symbol: not null })
                    {
                        ApplyDrawing((f, s) => PinEdits.PlacePinRow(f.Role, s, onGrid, outward, count, port: port));
                    }

                    return null;
                });
                break;
            case PropertyTextMode when symbol is not null:
                var text = PropertyTextChoices[_propertyIndex % PropertyTextChoices.Count];
                ApplyDrawing((_, s) => PinEdits.PlaceText(s, text, onGrid));
                _propertyIndex = NextPropertyIndex(_propertyIndex);
                break;
            case LinkMode:
                if (ComponentScene.HitTest(Scene, at, tolerance) is { } item && ComponentItems.PinOf(item) is { } symbolPin && function.PartPinOf(symbolPin) is { } pin)
                {
                    if (_linkFrom is { } from && from != pin)
                    {
                        Session.Apply(PinEdits.Link(from, pin, LinkKindFor(function)));
                        _linkFrom = null;
                    }
                    else
                    {
                        _linkFrom = pin;
                    }
                }

                break;
        }

        UpdatePrompt();
        HoverMode(mode, at);
    }

    /// <summary>The ghost of the pin to place: its point and its stub (CE-13).</summary>
    private void HoverMode(string mode, Point2 at)
    {
        if (mode is not (PinMode or PinRowMode) || CurrentFunction?.Symbol is not { } symbol)
        {
            Interaction.ToolPreviews = null;
            return;
        }

        var p = DrawSnap.Snap(at, DrawSnap.PinStep);
        var outward = _pinOutward ?? PinEdits.OutwardAt(symbol, p);
        var inward = outward switch
        {
            Direction.Left => new Point2(PinEdits.StubLength, 0),
            Direction.Right => new Point2(-PinEdits.StubLength, 0),
            Direction.Up => new Point2(0, -PinEdits.StubLength),
            _ => new Point2(0, PinEdits.StubLength),
        };
        Interaction.ToolPreviews = [DrawTools.Ring(p, 0.5, 0.5), [p, p + inward]];
    }

    /// <summary>New pins go to the port of the selected pin, else the first port, else P.</summary>
    private string PortForNewPins() =>
        Selection.Pin?.Port ?? (Session.Draft.Ports.Count > 0 ? Session.Draft.Ports[0].Id : PinEdits.DefaultPort);

    /// <summary>The next property text not placed yet from <paramref name="from"/> on (the same one when all are).</summary>
    private int NextPropertyIndex(int from)
    {
        var choices = PropertyTextChoices;
        var placed = CurrentFunction?.Symbol?.Anchors.Select(a => a.Name).ToHashSet(StringComparer.Ordinal) ?? [];
        for (var i = 0; i < choices.Count; i++)
        {
            var index = (from + i) % choices.Count;
            if (!placed.Contains(choices[index]))
            {
                return index;
            }
        }

        return from % choices.Count;
    }

    /// <summary>The kind of a new link from where it is drawn (CE-15): in a coil function a coil, else a short.</summary>
    private static InternalLinkKind LinkKindFor(ComponentFunction function) =>
        function.Role.Contains("coil", StringComparison.Ordinal) ? InternalLinkKind.Coil : InternalLinkKind.Short;

    internal static string PropertyName(string anchor) => anchor switch
    {
        SymbolAnchorNames.Tag => LibraryStrings.PropTag,
        SymbolAnchorNames.Description => LibraryStrings.PropDescription,
        SymbolAnchorNames.Part => LibraryStrings.PropPartNumber,
        SymbolAnchorNames.Value => LibraryStrings.PropValue,
        SymbolAnchorNames.CrossReference => LibraryStrings.PropCrossReference,
        SymbolAnchorNames.Contacts => LibraryStrings.PropContacts,
        "label.manufacturer" => LibraryStrings.PropManufacturer,
        "label.location" => LibraryStrings.PropLocation,
        _ when anchor.StartsWith("label.attr:", StringComparison.Ordinal) => anchor["label.attr:".Length..],
        _ => anchor,
    };

    private static string DirectionName(Direction? direction) => direction switch
    {
        null => LibraryStrings.DirAuto,
        Direction.Left => LibraryStrings.DirLeft,
        Direction.Right => LibraryStrings.DirRight,
        Direction.Up => LibraryStrings.DirUp,
        _ => LibraryStrings.DirDown,
    };

    private void EndGesture()
    {
        _pressAt = null;
        _dragItems = SymbolItems.None;
        _dragMoved = false;
        if (_boxStart is not null)
        {
            _boxStart = null;
            Interaction.ToolPreview = null;
        }

        _tool?.Cancel();
        Interaction.ToolPreviews = null;
    }

    private static bool Inside(Rect2 box, Rect2 b) => b.MinX >= box.MinX && b.MaxX <= box.MaxX && b.MinY >= box.MinY && b.MaxY <= box.MaxY;

    private static bool Contains(SymbolItems held, SymbolItems items) =>
        items.Primitives.All(held.Primitives.Contains) && items.Pins.All(held.Pins.Contains) && items.Anchors.All(held.Anchors.Contains);

    private static SymbolItems Union(SymbolItems a, SymbolItems b) =>
        SymbolItems.Of(a.Primitives.Concat(b.Primitives), a.Pins.Concat(b.Pins), a.Anchors.Concat(b.Anchors));

    private static SymbolItems Toggle(SymbolItems a, SymbolItems b) => SymbolItems.Of(
        a.Primitives.Except(b.Primitives).Concat(b.Primitives.Except(a.Primitives)),
        a.Pins.Except(b.Pins).Concat(b.Pins.Except(a.Pins)),
        a.Anchors.Except(b.Anchors).Concat(b.Anchors.Except(a.Anchors)));

    /// <summary>The items' owners on the canvas (what the renderer highlights).</summary>
    private static IEnumerable<EntityRef> Owners(SymbolItems items) =>
        items.Primitives.Select(ComponentItems.Primitive).Concat(items.Pins.Select(ComponentItems.Pin)).Concat(items.Anchors.Select(ComponentItems.Anchor));
}
