// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The drawing of the component editor (CE-10…CE-12): the active tool, the select tool's click / window / crossing /
/// drag, nudges, R, M, Del and the one-key tools. Pointer and keys come from the view in world millimetres; every
/// finished shape or change is one named edit of the session. A drawing the part does not own is never changed here
/// (D-86): the tools stay off and the prompt says why.
/// </summary>
public sealed partial class PartEditorViewModel
{
    public const string SelectTool = "select";

    private IDrawTool? _tool;
    private string _lastTool = DrawTools.Line;
    private Point2? _pressAt;
    private SymbolItems _dragItems = SymbolItems.None;
    private bool _dragMoved;
    private Point2? _boxStart;

    // The connection modes (CE-13...CE-15): pin, pin row, property text, link - not shapes, so not IDrawTools.
    private string? _mode;
    private Direction? _pinOutward;
    private int _propertyIndex;
    private LocalPinRef? _linkFrom;

    public const string PinMode = "pin";

    public const string PinRowMode = "pinrow";

    public const string PropertyTextMode = "prop";

    public const string LinkMode = "link";

    /// <summary>The property texts in the order the K tool offers them (CE-14); <see cref="PropertyTextChoices"/> adds the part's own.</summary>
    public static IReadOnlyList<string> PropertyTexts { get; } =
        [SymbolAnchorNames.Tag, SymbolAnchorNames.Description, SymbolAnchorNames.Part, SymbolAnchorNames.Value, SymbolAnchorNames.CrossReference, SymbolAnchorNames.Contacts];

    /// <summary>CR-19: what K places - the fixed texts, the maker and the location, then an anchor for each attribute of the part.</summary>
    public IReadOnlyList<string> PropertyTextChoices =>
    [
        .. PropertyTexts.Take(4),
        TextField.AnchorName(TextField.Manufacturer),
        TextField.AnchorName(TextField.Location),
        .. PartAttributes.Keys(Session.Draft, _host.Library.AttributeDefs).Select(k => TextField.AnchorName(TextField.Attribute(k))),
        .. PropertyTexts.Skip(4),
    ];

    [ObservableProperty]
    private string _activeTool = SelectTool;

    /// <summary>D-95: the floating palette over the canvas, the running tool pressed.</summary>
    public IReadOnlyList<PaletteTool> Palette { get; } = PaletteTool.Create();

    [RelayCommand]
    private void UseTool(PaletteTool? tool)
    {
        if (tool is not null)
        {
            SetTool(tool.Id);
        }
    }

    partial void OnActiveToolChanged(string value)
    {
        foreach (var tool in Palette)
        {
            tool.IsActive = tool.Id == value;
        }
    }

    /// <summary>The drawing on the canvas may be drawn on: an editable session and a drawing - the part's own, or a shared
    /// or read-only one that the first edit copies into the part (D-96).</summary>
    public bool CanDraw => !Session.IsReadOnly && CurrentFunction is { Symbol: not null };

    /// <summary>D-98: a pin row dropped on the drawing - its connection point there, on the pin grid and pointing away
    /// from the body; one step (a drawing the part does not own is copied first, D-96).</summary>
    public bool PlacePartPinAt(LocalPinRef pin, Point2 at)
    {
        if (!CanDraw)
        {
            return false;
        }

        var onGrid = DrawSnap.Snap(at, DrawSnap.PinStep);
        return ApplyDrawing((f, s) => PinEdits.PlaceExistingPin(f.Role, s, pin, onGrid, PinEdits.OutwardAt(s, onGrid)));
    }

    /// <summary>D-96: the first edit of a drawing the part did not own made the part's own copy (the notice's text).</summary>
    public event EventHandler<string>? CopiedOnWrite;

    /// <summary>
    /// D-96: applies an edit of the drawing on the canvas, built by <paramref name="make"/> for the function and its
    /// symbol. On a drawing the part does not own, the part's own copy is made first and the edit is made on the copy, in
    /// one undo step; <see cref="CopiedOnWrite"/> says so. A shared symbol itself is never changed from a part this way
    /// (*Edit the shared symbol* does that, on purpose).
    /// </summary>
    private bool ApplyDrawing(Func<ComponentFunction, LibrarySymbol, IPartEdit> make)
    {
        if (Session.IsReadOnly || CurrentFunction is not { Symbol: { } symbol } function)
        {
            return false;
        }

        if (function.CanDraw)
        {
            return Session.Apply(make(function, symbol));
        }

        var copyId = FunctionEdits.FreeSymbolId(Session.State, function.Role, _lookup);
        var copy = FunctionEdits.CopyForThisPart(function, copyId);
        if (!copy.Apply(Session.State).Symbols.TryGetValue(copyId, out var own))
        {
            return false;
        }

        var ownFunction = function with { Map = function.Map with { Symbol = copyId }, Symbol = own, Source = DrawingSource.Own, UsedBy = [] };
        var edit = make(ownFunction, own);
        if (!Session.Apply(new ComponentEdit(edit.Description, d => edit.Apply(copy.Apply(d)))))
        {
            return false;
        }

        CopiedOnWrite?.Invoke(this, LibraryStrings.Format(LibraryStrings.NoticeCopiedOnWrite, function.SymbolId.Value, copyId.Value));
        return true;
    }

    /// <summary>The drawing items the selection holds, a pin picked in the table included.</summary>
    public SymbolItems SelectedItems =>
        !Selection.Items.IsEmpty ? Selection.Items
        : Selection.Pin is { } pin && CurrentFunction?.SymbolPinOf(pin) is { } symbolPin ? SymbolItems.Of(pins: [symbolPin])
        : SymbolItems.None;

    /// <summary>Arms a tool by id (<see cref="DrawTools"/>, or <see cref="SelectTool"/>); refused on a drawing the part
    /// does not own.</summary>
    public void SetTool(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        EndGesture();
        _mode = null;
        _linkFrom = null;
        if (id is PinMode or PinRowMode or PropertyTextMode or LinkMode)
        {
            _tool = null;

            // A link is data of the part, drawn or not; a pin or a property text changes the drawing (D-86).
            if (id != LinkMode && !CanDraw)
            {
                ActiveTool = SelectTool;
                Prompt = LibraryStrings.PromptReadOnlyDrawing;
                return;
            }

            _mode = id;
            _lastTool = id;
            _pinOutward = null;
            if (id == PropertyTextMode)
            {
                _propertyIndex = NextPropertyIndex(0);
            }

            ActiveTool = id;
            UpdatePrompt();
            return;
        }

        if (id == SelectTool || DrawTools.Create(id) is not { } tool)
        {
            _tool = null;
            ActiveTool = SelectTool;
            UpdatePrompt();
            return;
        }

        if (!CanDraw)
        {
            _tool = null;
            ActiveTool = SelectTool;
            Prompt = LibraryStrings.PromptReadOnlyDrawing;
            return;
        }

        _tool = tool;
        _lastTool = id;
        ActiveTool = id;
        UpdatePrompt();
    }

    /// <summary>PARTEDIT &lt;action&gt; (the ribbon, CE-10): a tool, a change of the selection, or an editor action.</summary>
    public void Run(string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        switch (action)
        {
            case "rotate":
                ChangeSelection(SymbolEdits.Turn);
                break;
            case "mirror":
                ChangeSelection(SymbolEdits.Mirror);
                break;
            case "delete":
                DeleteSelection();
                break;
            case "fit":
                FitRequested?.Invoke(this, EventArgs.Empty);
                break;
            case "drawnew":
                DrawNewFunction();
                break;
            case "addsymbol":
                _ = AddFunctionFromSymbolAsync();
                break;
            case "box":
                GenerateBox();
                break;
            case "pinsbox":
                DrawPins(PinGrouping.OneBox);
                break;
            case "pinsgroup":
                DrawPins(PinGrouping.ByIoGroup);
                break;
            case "pinsport":
                DrawPins(PinGrouping.ByPort);
                break;
            case "svg":
                if (CanDraw)
                {
                    ImportSvgRequested?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    Prompt = LibraryStrings.PromptReadOnlyDrawing;
                }

                break;
            case "insertsym":
                _ = InsertGraphicsFromSymbolAsync();
                break;
            default:
                if (action is SelectTool or PinMode or PinRowMode or PropertyTextMode or LinkMode || DrawTools.Ids.Contains(action))
                {
                    SetTool(action);
                }
                else if (Actions.FirstOrDefault(a => a.Id == action) is { } editorAction && editorAction.Command.CanExecute(null))
                {
                    editorAction.Command.Execute(null);
                }

                break;
        }
    }

    /// <summary>The symbol selection of *Add function ▸ From a library symbol…*: the dialog by default; tests answer it.</summary>
    public Func<IReadOnlyList<LibrarySymbol>, Task<LibrarySymbol?>> PickSymbol { get; set; }

    /// <summary>*Add function ▸ From a library symbol…* (DL-09, CE §9): the project's symbols and the libraries', the
    /// chosen one drawn by a new auto-mapped role, which is then shown.</summary>
    public async Task AddFunctionFromSymbolAsync()
    {
        if (Session.IsReadOnly || IsSymbolMode)
        {
            return;
        }

        var project = _host.Store?.Current.LocalSymbols.Values ?? [];
        var offered = project.Concat(_host.Library.Catalog.Symbols).DistinctBy(s => s.Id).ToList();
        if (await PickSymbol(offered).ConfigureAwait(true) is not { } symbol)
        {
            return;
        }

        var edit = FunctionEdits.AddFromSymbol(Session.Draft, symbol);
        var before = Session.Draft.SymbolMaps.Select(m => m.Role).ToHashSet(StringComparer.Ordinal);
        if (Session.Apply(edit) && Session.Draft.SymbolMaps.FirstOrDefault(m => !before.Contains(m.Role)) is { } added)
        {
            Select(EditorSelection.Function(added.Role));
        }
    }

    private async Task<LibrarySymbol?> ShowSymbolPickerAsync(IReadOnlyList<LibrarySymbol> symbols)
    {
        var picker = new SymbolPickerViewModel(symbols);
        await _host.ShowDialogAsync(new Views.SymbolPickerDialog { DataContext = picker }).ConfigureAwait(true);
        return picker.Result;
    }

    /// <summary>Insert ▸ Import SVG… (SD-10): the view picks the file and gives its bytes to <see cref="ImportSvg(byte[])"/>.</summary>
    public event EventHandler? ImportSvgRequested;

    /// <summary>SD-10: asks the height on the page (10 mm by default), then imports.</summary>
    public void ImportSvg(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        _host.Ask("SVGIMPORT", LibraryStrings.AskSvgHeight, answer =>
        {
            var height = double.TryParse(answer.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h) && h > 0 ? h : 10;
            ImportSvg(bytes, height);
            return null;
        });
    }

    /// <summary>SD-10: the SVG's shapes added to the current own drawing in one step "Import SVG"; says how many were
    /// read and skipped, or why none.</summary>
    public bool ImportSvg(byte[] bytes, double heightMm)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (!CanDraw)
        {
            Show(LibraryStrings.PromptReadOnlyDrawing, error: true);
            return false;
        }

        var read = SvgImport.Read(bytes, heightMm);
        if (read.Error is { } error)
        {
            Show(error, error: true);
            return false;
        }

        ApplyDrawing((_, symbol) => SymbolEdits.AddMany(symbol, read.Shapes, LibraryStrings.StepImportSvg));
        Show(LibraryStrings.Format(LibraryStrings.SvgImported, read.Shapes.Count, read.Skipped), error: false);
        FitRequested?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Insert ▸ Graphics from a symbol… (CE-10): the chosen symbol's graphics, not its pins or the graphics bound
    /// to them, added to the current own drawing in one step.</summary>
    public async Task InsertGraphicsFromSymbolAsync()
    {
        if (!CanDraw)
        {
            Prompt = LibraryStrings.PromptReadOnlyDrawing;
            return;
        }

        var project = _host.Store?.Current.LocalSymbols.Values ?? [];
        var offered = project.Concat(_host.Library.Catalog.Symbols).DistinctBy(s => s.Id).ToList();
        if (await PickSymbol(offered).ConfigureAwait(true) is not { } source || !CanDraw)
        {
            return;
        }

        var graphics = source.Graphics.Where(g => g.Pin is null).ToList();
        if (graphics.Count > 0)
        {
            ApplyDrawing((_, symbol) => SymbolEdits.AddMany(symbol, graphics, LibraryStrings.Format(LibraryStrings.StepInsertGraphics, source.Id.Value)));
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>*Generate box drawing* (K-04): the current own drawing redrawn as a box of every part pin; with no function
    /// yet, a new own drawing first. A drawing the part does not own is refused (D-86).</summary>
    public void GenerateBox()
    {
        if (Session.IsReadOnly)
        {
            return;
        }

        if (CurrentFunction is null)
        {
            DrawNewFunction();
        }

        if (CanDraw)
        {
            ApplyDrawing((function, symbol) => BoxDrawing.Generate(function.Role, symbol));
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Prompt = LibraryStrings.PromptReadOnlyDrawing;
        }
    }

    /// <summary>*Draw a new function* (Component tab): an own empty drawing under the next free role name.</summary>
    private void DrawNewFunction()
    {
        if (Session.IsReadOnly || IsSymbolMode)
        {
            return;
        }

        var part = Session.Draft;
        var role = Enumerable.Range(1, 99).Select(i => i == 1 ? "symbol" : $"symbol-{i}").First(r => part.SymbolMaps.All(m => m.Role != r));
        if (Session.Apply(FunctionEdits.DrawNew(role, FunctionEdits.FreeSymbolId(Session.State, role, _lookup), string.IsNullOrWhiteSpace(part.Description) ? part.Mpn : part.Description)))
        {
            Select(EditorSelection.Function(role));
        }
    }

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
