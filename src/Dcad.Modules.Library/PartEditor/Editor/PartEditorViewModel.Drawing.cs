// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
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

    // ADR 0022 D4: the shared controller picks, windows, drags, reshapes and runs the kit's tools; the editor keeps its own modes.
    private readonly DrawingController _drawing;
    private string _lastTool = DrawTools.Line;
    private bool _dragShown;
    private bool _syncingDrawing;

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

    /// <summary>Arms a tool by id (<see cref="DrawTools"/>, a connection mode, or <see cref="SelectTool"/>); refused on a
    /// drawing the part cannot draw on.</summary>
    public void SetTool(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        _mode = null;
        _linkFrom = null;
        Interaction.ToolPreviews = null;
        _drawing.SetTool(null);
        if (id is PinMode or PinRowMode or PropertyTextMode or LinkMode)
        {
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

        if (id == SelectTool || !DrawTools.Ids.Contains(id))
        {
            ActiveTool = SelectTool;
            UpdatePrompt();
            return;
        }

        if (!CanDraw || !_drawing.SetTool(id))
        {
            ActiveTool = SelectTool;
            Prompt = LibraryStrings.PromptReadOnlyDrawing;
            return;
        }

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
}
