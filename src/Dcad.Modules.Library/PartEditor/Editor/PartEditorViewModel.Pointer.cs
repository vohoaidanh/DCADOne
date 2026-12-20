// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The canvas gestures of the component editor (CE-10…CE-15). ADR 0022 D4: selecting, the window, dragging, grips and the kit's tools
/// are the shared <see cref="DrawingController"/>'s (over <see cref="DrawingHost"/>); what is left here is the editor's own - the
/// connection modes (pin, pin row, property text, link), the keys that turn a pin with its direction (R, M), and the steps of Esc past
/// the drawing (the function, then the component).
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

        if (_drawing.Tool is not null)
        {
            if (clickCount >= 2)
            {
                _drawing.Key(ToolKey.Enter);
            }
            else
            {
                _drawing.Press(at, modifiers, tolerance);
            }

            return;
        }

        if (_mode is { } mode)
        {
            PressMode(mode, function, at, tolerance);
            return;
        }

        _drawing.Press(at, modifiers, tolerance);

        // A click on nothing shows the function (Shift / Ctrl keep what is held).
        if (_drawing.Selection.Count == 0 && !modifiers.HasFlag(ToolModifiers.Shift) && !modifiers.HasFlag(ToolModifiers.Ctrl)
            && (Selection.Kind != SelectionKind.Function || Selection.Role != function.Role))
        {
            Select(EditorSelection.Function(function.Role));
        }
    }

    /// <param name="tolerance">How near an object snap must be, in world mm (a few pixels at the current zoom); null keeps the last.</param>
    public void PointerMoved(Point2 at, ToolModifiers modifiers, double? tolerance = null)
    {
        if (_drawing.Tool is null && _mode is { } mode)
        {
            HoverMode(mode, at);
            return;
        }

        _drawing.Move(at, modifiers, tolerance);
    }

    public void PointerReleased(Point2 at, ToolModifiers modifiers)
    {
        if (_drawing.Tool is null && _mode is null)
        {
            _drawing.Move(at, modifiers); // a release where no move was seen still ends the window there
            _drawing.Release(at, modifiers);
        }
    }

    /// <summary>A key on the canvas (CE-10, CE-11); true when the editor took it. Every letter is the editor's while its
    /// canvas has the focus, so a page's one-key command never runs here.</summary>
    public bool KeyPressed(string key, ToolModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(key);
        var busy = _drawing.Tool is { IsBusy: true } || _drawing.Typed.Length > 0; // a point being typed takes Enter and Backspace
        switch (key)
        {
            case "Enter":
                if (busy)
                {
                    _drawing.Key(ToolKey.Enter);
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
            case "Space" when !busy && _mode is null:
                SetTool(_lastTool);
                return true;
            case "Back" when busy:
                _drawing.Key(ToolKey.Backspace);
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
        if (letter == 'C' && busy && _drawing.Tool?.Id == DrawTools.Polyline)
        {
            _drawing.Key(ToolKey.Close);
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

    /// <summary>Esc (CE-11): a shape in progress goes; again, the tool goes; again, the drawing selection goes; then the function.</summary>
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

        if (_drawing.Tool is { IsBusy: true } || _drawing.Typed.Length > 0)
        {
            _drawing.Escape();
            return;
        }

        if (_drawing.Tool is not null)
        {
            SetTool(SelectTool);
            return;
        }

        if (CurrentFunction is { } function && Selection.Kind is SelectionKind.Drawing or SelectionKind.Pin)
        {
            Select(EditorSelection.Function(function.Role));
        }
        else if (Selection.Kind == SelectionKind.Function)
        {
            Select(EditorSelection.Component);
        }
    }

    /// <summary>The controller changed what it shows or holds: its selection becomes the editor's; its rubber band, window,
    /// grips and a drag are drawn.</summary>
    private void OnDrawingChanged(object? sender, EventArgs e)
    {
        if (!_syncingDrawing && CurrentFunction is { } function)
        {
            var held = _drawing.Selection;
            if (!held.SetEquals(ComponentItems.IdsOf(SelectedItems)))
            {
                _syncingDrawing = true;
                try
                {
                    SelectItems(function, ComponentItems.ItemsOf(held));
                }
                finally
                {
                    _syncingDrawing = false;
                }
            }
        }

        var dragging = _drawing.Tool is null && _drawing.Window is null && _drawing.DragOffset != Point2.Origin;
        if (_drawing.Window is { } window)
        {
            Interaction.ToolPreviews = null;
            if (_drawing.WindowIsInside)
            {
                Interaction.ShowSelectionBox(new Point2(window.MinX, window.MinY), new Point2(window.MaxX, window.MaxY));
            }
            else
            {
                Interaction.ShowSelectionBox(new Point2(window.MaxX, window.MaxY), new Point2(window.MinX, window.MinY)); // CE-12: crossing
            }
        }
        else
        {
            Interaction.ToolPreview = null;
            Interaction.ToolPreviews = !dragging && _drawing.Preview is { Count: > 0 } preview ? preview : null;
        }

        Interaction.ToolPreviewRefused = _drawing.DragRefused;
        Interaction.Grips = _drawing.Grips;
        Interaction.Snap = SnapResult.Of(_drawing.SnapMark);
        ShowDrag(dragging);
        UpdatePrompt();
    }

    /// <summary>The editor's selection given to the controller (a pin picked in the table, a card, Esc), unless it came from there.</summary>
    private void PushSelectionToDrawing()
    {
        if (!_syncingDrawing && !_drawing.Selection.SetEquals(ComponentItems.IdsOf(SelectedItems)))
        {
            _syncingDrawing = true;
            try
            {
                _drawing.Select(ComponentItems.IdsOf(SelectedItems));
            }
            finally
            {
                _syncingDrawing = false;
            }
        }
    }

    /// <summary>A drag shows the drawing as it would be, pins and their stubs together; when it ends the drawing is shown again.</summary>
    private void ShowDrag(bool dragging)
    {
        if (dragging && CurrentFunction is { Symbol: { } symbol } function)
        {
            var preview = SymbolEdits.Move(symbol, ComponentItems.ItemsOf(_drawing.Editable), _drawing.DragOffset).Apply(Session.State);
            var moved = ComponentFunctions.Of(preview, _lookup).FirstOrDefault(f => f.Role == function.Role);
            Scene = ComponentScene.Build(moved, preview.Part, _host.Library.Catalog, ShowSymbolPins);
            _dragShown = true;
        }
        else if (_dragShown)
        {
            _dragShown = false;
            Scene = ComponentScene.Build(CurrentFunction, Session.Draft, _host.Library.Catalog, ShowSymbolPins);
        }
    }

    /// <summary>The text tool asked for a text: asked on the command line, added through the controller (one step).</summary>
    private void OnTextRequested(object? sender, Point2 at) =>
        _host.Ask("PARTTEXT", LibraryStrings.AskText, answer =>
        {
            if (!string.IsNullOrWhiteSpace(answer))
            {
                _drawing.Add(new TextPrimitive(at, answer.Trim(), 2.5), LibraryStrings.ShapeText);
            }

            return null;
        });

    private void ChangeSelection(Func<LibrarySymbol, SymbolItems, IPartEdit> edit)
    {
        if (CanDraw && SelectedItems is { IsEmpty: false } items)
        {
            ApplyDrawing((_, symbol) => edit(symbol, items));
        }
    }

    private bool DeleteSelection()
    {
        if (!CanDraw || CurrentFunction is not { } function || SelectedItems.IsEmpty)
        {
            return false;
        }

        _drawing.Delete();
        Select(EditorSelection.Function(function.Role));
        return true;
    }

    /// <summary>Arrows move the selection one snap step (Alt: the fine step; a pin or a property text: the pin grid).</summary>
    private bool Nudge(string key, ToolModifiers modifiers)
    {
        if (!CanDraw || SelectedItems is not { IsEmpty: false } items)
        {
            return false;
        }

        var step = items.Pins.Count > 0 || items.Anchors.Count > 0 ? DrawSnap.PinStep : DrawSnap.Step(modifiers.HasFlag(ToolModifiers.Alt));
        _drawing.Nudge(key switch
        {
            "Left" => new Point2(-step, 0),
            "Right" => new Point2(step, 0),
            "Up" => new Point2(0, step),
            _ => new Point2(0, -step),
        });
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

    /// <summary>A character of a point typed for the armed drawing tool (CR-35 step 6d: <c>25</c>, <c>25&lt;90</c>, <c>@10,5</c>); false when
    /// no drawing tool is armed (a connection mode or selecting).</summary>
    public bool TypeChar(char c) => CanDraw && _drawing.TypeChar(c);

    private void UpdatePrompt() => Prompt = _drawing.Tool is not null ? _drawing.Prompt : _mode switch
    {
        PinMode when IsSymbolMode => LibraryStrings.Format(LibraryStrings.PromptPoint, NextPoint() ?? string.Empty, DirectionName(_pinOutward)),
        PinMode => LibraryStrings.Format(LibraryStrings.PromptPin, DirectionName(_pinOutward)),
        PinRowMode => LibraryStrings.Format(LibraryStrings.PromptPinRow, DirectionName(_pinOutward)),
        PropertyTextMode => LibraryStrings.Format(LibraryStrings.PromptPropertyText, PropertyName(PropertyTextChoices[_propertyIndex % PropertyTextChoices.Count])),
        LinkMode => _linkFrom is { } from ? LibraryStrings.Format(LibraryStrings.PromptLink2, from.Pin) : LibraryStrings.PromptLink1,
        _ when _drawing.Note.Length > 0 => _drawing.Note,
        _ => IsSymbolMode ? LibraryStrings.PromptSelectSymbol : LibraryStrings.PromptSelect,
    };

    private void PressMode(string mode, ComponentFunction function, Point2 at, double tolerance)
    {
        var symbol = function.Symbol;
        var onGrid = DrawSnap.Snap(at, DrawSnap.PinStep);
        switch (mode)
        {
            case PinMode when IsSymbolMode:
                PlaceNextPoint(onGrid);
                break;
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
                        ApplyDrawing((f, s) => PinEdits.PlacePinRow(f.Role, s, onGrid, outward, count, port: port,
                            names: IsSymbolMode ? SymbolPoints.NextMany(s, SymbolType, count) : null));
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

        if (_mode is null)
        {
            return; // the last point of the type was placed: the select tool is back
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
        Selection.Pin?.Port ?? (Session.Draft.ConnectionPoints.Count > 0 ? Session.Draft.ConnectionPoints[0].Id : PinEdits.DefaultPort);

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

    /// <summary>The items' owners on the canvas (what the renderer highlights).</summary>
    private static IEnumerable<EntityRef> Owners(SymbolItems items) =>
        items.Primitives.Select(ComponentItems.Primitive).Concat(items.Pins.Select(ComponentItems.Pin)).Concat(items.Anchors.Select(ComponentItems.Anchor));
}
