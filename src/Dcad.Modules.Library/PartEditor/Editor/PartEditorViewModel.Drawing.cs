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
        .. PartAttributes.Keys(Session.Draft, _host.Library.Catalog).Select(k => TextField.AnchorName(TextField.Attribute(k))),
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

    /// <summary>The drawing on the canvas may be drawn on: the symbol editor's own symbol in an editable session. A part has
    /// no drawing (P9, ADR 0023 §2): its canvas is a preview of the symbols its functions are drawn by.</summary>
    public bool CanDraw => IsSymbolMode && !Session.IsReadOnly && CurrentFunction is { Symbol: not null };

    /// <summary>Applies an edit of the drawing on the canvas, built by <paramref name="make"/> for the function and its
    /// symbol; refused where <see cref="CanDraw"/> is not.</summary>
    private bool ApplyDrawing(Func<ComponentFunction, LibrarySymbol, IPartEdit> make) =>
        CanDraw && CurrentFunction is { Symbol: { } symbol } function && Session.Apply(make(function, symbol));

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
        _pointToPlace = null;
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

            if (id == LinkMode && IsSymbolMode)
            {
                ActiveTool = SelectTool; // the links are the function type's (ADR 0023 §8)
                UpdatePrompt();
                return;
            }

            if (id is PinMode or PinRowMode && IsSymbolMode && NextPoint() is null)
            {
                ActiveTool = SelectTool;
                Prompt = LibraryStrings.Format(LibraryStrings.PromptNoMorePoints, SymbolTypeName);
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
            case "addsymbol":
                BackgroundTask.Run(AddFunctionFromSymbolAsync());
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
                BackgroundTask.Run(InsertGraphicsFromSymbolAsync());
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
        var before = Session.Draft.Functions.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        if (Session.Apply(edit) && Session.Draft.Functions.FirstOrDefault(m => !before.Contains(m.Id)) is { } added)
        {
            Select(EditorSelection.Function(added.Id));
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

}
