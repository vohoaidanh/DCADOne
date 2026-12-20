// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A line of the Checks pane (PE-08); a click selects what it names.</summary>
public sealed record CheckRow(PartCheckSeverity Severity, string Message, string? Field)
{
    public bool IsError => Severity == PartCheckSeverity.Error;
}

/// <summary>
/// The component editor tab (CE-01, CE-02; D-82, D-83): a frame over one <see cref="PartEditSession"/>. Left the
/// structure (the component, its functions, ports, links, checks); centre the drawing of the selected function on the
/// page canvas; right the Properties sections of the selection (<see cref="PartEditorSections.All"/>); below the Pins,
/// Links and Checks tables. One selection is shared by all of them. It keeps its own history and is saved on its own
/// (D-81). Nothing here changes the part except through the session's named edits.
/// </summary>
public sealed partial class PartEditorViewModel : ObservableObject, IEditHistory, ISaveableDocument, IDocumentTitle, IDisposable
{
    private readonly IUiHost _host;
    private readonly Func<IPartSaveTarget, PartId, bool> _isTaken;
    private readonly ISymbolLookup _lookup;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private Scene _scene = new([]);

    [ObservableProperty]
    private string? _barText;

    /// <summary>P9 (ADR 0023 §2): the calm chip over a part's function - the symbol it is drawn by, shown as a preview.</summary>
    [ObservableProperty]
    private string? _drawingChip;

    [ObservableProperty]
    private PinRow? _selectedPinRow;

    /// <summary>D-94: the symbol's own pin names on the drawing (off: only the part pins).</summary>
    [ObservableProperty]
    private bool _showSymbolPins;

    /// <summary>What the canvas waits for (CE-11), shown under it.</summary>
    [ObservableProperty]
    private string _prompt = LibraryStrings.PromptSelect;

    private bool _syncing;

    public PartEditorViewModel(IUiHost host, PartEditSession session, Func<IPartSaveTarget, PartId, bool>? isTaken = null, ISymbolLookup? lookup = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(session);
        _host = host;
        Session = session;
        _isTaken = isTaken ?? ((_, _) => false);
        _lookup = lookup ?? new HostSymbolLookup(host, session.Target);
        ConfirmSave = ShowSavePreviewAsync;
        PickSymbol = ShowSymbolPickerAsync;
        var context = new PartEditorContext(session, host.Library) { Lookup = _lookup, OpenSymbol = id => host.RunCommand($"EDITSYMBOL {id}"), TypeOf = TypeOf, SelectPoint = SelectPoint };
        Sections = [.. PartEditorSections.All.Select(make => make(context))];
        Actions = PartEditorActions.All(this);
        Interaction = new InteractionState(new Viewport(Point2.Origin, Viewport.FullSizeZoom * 4, 800, 600));
        _drawing = new DrawingController(new DrawingHost(this));
        _drawing.FollowObjectSnaps(() => host.DrawingModes.Snap); // SNAP (F3) on the status bar
        _drawing.Changed += OnDrawingChanged;
        _drawing.TextRequested += OnTextRequested;
        Session.Changed += OnSessionChanged;
        Refresh();
        UpdatePrompt();
    }

    public event EventHandler? HistoryChanged;

    public event EventHandler? DirtyChanged;

    public event EventHandler? TitleChanged;

    /// <summary>A check was clicked: the view focuses the field with this key in the Properties pane.</summary>
    public event EventHandler<string>? FocusRequested;

    /// <summary>The drawing shown changed to another function: the view fits it (CE-03).</summary>
    public event EventHandler? FitRequested;

    /// <summary>D-93: a navigation row asked for a table below the canvas (0 pins, 1 links, 2 checks).</summary>
    public event EventHandler<int>? TableRequested;

    public PartEditSession Session { get; }

    /// <summary>Every Properties section, in list order; <see cref="VisibleSections"/> are those of the selection.</summary>
    public IReadOnlyList<PartEditorSection> Sections { get; }

    public ObservableCollection<PartEditorSection> VisibleSections { get; } = [];

    public IReadOnlyList<PartEditorAction> Actions { get; }

    public ObservableCollection<CheckRow> Checks { get; } = [];

    /// <summary>P9: the part's functions as cards, in order, each with its block's symbol as a preview.</summary>
    public ObservableCollection<DrawingCard> DrawingCards { get; } = [];

    public ObservableCollection<PinRow> Pins { get; } = [];

    /// <summary>D-98: what the pin grid lists - the rows that pass <see cref="PinFilter"/>, under group headers.</summary>
    public ObservableCollection<object> PinGridItems { get; } = [];

    [ObservableProperty]
    private string? _pinFilter;

    [ObservableProperty]
    private bool _groupPinsByDrawing = true;

    /// <summary>The grid's selected item: a row selects its pin, a group header nothing.</summary>
    [ObservableProperty]
    private object? _selectedGridItem;

    partial void OnPinFilterChanged(string? value) => RefreshGrid();

    partial void OnGroupPinsByDrawingChanged(bool value) => RefreshGrid();

    partial void OnSelectedGridItemChanged(object? value)
    {
        if (value is PinRow row)
        {
            SelectedPinRow = row;
        }

    }

    public ObservableCollection<LinkRow> Links { get; } = [];

    /// <summary>The bar's buttons (CE-02): add a first function.</summary>
    public ObservableCollection<SectionAction> BarActions { get; } = [];

    /// <summary>The canvas's selection, hover and tool previews (the page canvas's own interaction layer).</summary>
    public InteractionState Interaction { get; }

    /// <summary>The functions of the draft, as last read.</summary>
    public IReadOnlyList<ComponentFunction> Functions { get; private set; } = [];

    /// <summary>The one selection of the editor (D-83).</summary>
    public EditorSelection Selection { get; private set; } = EditorSelection.Component;

    /// <summary>The function whose drawing is on the canvas, or null when the part has none.</summary>
    public ComponentFunction? CurrentFunction { get; private set; }

    public bool HasBar => !string.IsNullOrEmpty(BarText);

    public bool HasDrawingChip => !string.IsNullOrEmpty(DrawingChip);

    public bool IsReadOnly => Session.IsReadOnly;

    public string PinsTabTitle => $"{LibraryStrings.TabPins} {Pins.Count}";

    public string LinksTabTitle => $"{LibraryStrings.TabLinks} {Links.Count}";

    /// <summary>D-93 *Changes*: what the pins became against the saved part, then each step since the save. Read once per
    /// change of the draft (<see cref="RefreshChanges"/>), not on each get.</summary>
    public IReadOnlyList<string> Changes { get; private set; } = [];

    public int ChangeCount { get; private set; }

    public bool HasNoChanges => Changes.Count == 0;

    public string ChangesTabTitle => ChangeCount == 0 ? LibraryStrings.TabChanges : $"{LibraryStrings.TabChanges} {ChangeCount}";

    public string ChecksTabTitle => Checks.Count == 0 ? LibraryStrings.TabChecks : $"{LibraryStrings.TabChecks} {(Checks.Any(c => c.IsError) ? "✖" : "⚠")} {Checks.Count}";

    /// <summary>PE-03: "acme/f-20 · My library · revision 3".</summary>
    public string Header => string.Join("  ·  ", Session.Draft.Id.Value, Session.Target.Name,
        LibraryStrings.Format(LibraryStrings.EditorRevision, Session.Draft.Revision.ToString(CultureInfo.InvariantCulture)));

    /// <summary>D-92: the header's name - the MPN, else the id.</summary>
    public string HeaderTitle => string.IsNullOrWhiteSpace(Session.Draft.Mpn) ? Session.Draft.Id.Value : Session.Draft.Mpn;

    /// <summary>D-92: where the part lives - "My library  ▸  Relay  ▸  acme/k-40".</summary>
    public string Breadcrumb => string.Join("  ▸  ", Session.Target.Name, CategoryNames.Of(_host.Library.Catalog, Session.Draft.Group), Session.Draft.Id.Value);

    public string RevisionText => LibraryStrings.Format(LibraryStrings.HeaderRevision, Session.Draft.Revision.ToString(CultureInfo.InvariantCulture));

    /// <summary>D-92: no check left - the header says *Complete*; else *N to finish*, a click goes to the first.</summary>
    public bool IsComplete => Checks.Count == 0;

    public bool HasErrors => Checks.Any(c => c.IsError);

    public string StatusText => IsComplete ? LibraryStrings.HeaderComplete : LibraryStrings.Format(LibraryStrings.HeaderToFinish, Checks.Count);

    /// <summary>D-92: the header's picture - the first drawing, else the generated box of the pins, else none.</summary>
    public SymbolDef? Thumbnail { get; private set; }

    /// <summary>The header's two buttons, from the action table (D-78).</summary>
    public PartEditorAction SaveAction => Actions.Single(a => a.Id == "save");

    public PartEditorAction PlaceAction => Actions.Single(a => a.Id == "place");

    /// <summary>The header's status was clicked: the view shows the Checks table.</summary>
    public event EventHandler? ChecksRequested;

    /// <summary>The part number or the symbol's name, with ● while there are unsaved changes (PE-01).</summary>
    public string Title => (Session.IsDirty ? "● " : string.Empty) + (string.IsNullOrWhiteSpace(Session.Draft.Mpn) ? Session.Draft.Id.Value : Session.Draft.Mpn);

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public bool IsDirty => Session.IsDirty;

    public bool CanUndo => Session.CanUndo;

    public bool CanRedo => Session.CanRedo;

    public string? UndoDescription => Session.UndoDescription;

    public string? RedoDescription => Session.RedoDescription;

    public void Undo() => Session.Undo();

    public void Redo() => Session.Redo();

    /// <summary>PE-02: the checks, a new part's id not taken in its target, then the target with the part's own symbols.
    /// Said in the editor and as a toast; false when it did not save.</summary>
    public async Task<bool> SaveAsync()
    {
        var preview = new SavePreviewStep(_lookup, () => _host.Store?.Current, ConfirmSave);
        var result = await Session.SaveAsync([new ChecksStep(), new IdFreeStep(_isTaken), preview]).ConfigureAwait(true);
        if (!result.Succeeded)
        {
            if (!string.IsNullOrEmpty(result.Message))
            {
                Show(result.Message, error: true);
            }

            return false;
        }

        var saved = result.Part ?? Session.Draft;
        var text = IsSymbolMode ? LibraryStrings.Format(LibraryStrings.SymbolSaved, saved.Mpn, Session.Target.Name)
            : LibraryStrings.Format(LibraryStrings.EditorSaved, saved.Mpn, saved.Revision, Session.Target.Name);
        if (!IsSymbolMode && result.SymbolCount > 0)
        {
            text += " " + LibraryStrings.Format(LibraryStrings.SavedSymbols, result.SymbolCount);
        }

        Show(text, error: false);
        _host.Report(text, MessageSeverity.Success);
        return true;
    }

    /// <summary>The save preview's question (K-06): the Save preview dialog by default; tests answer it.</summary>
    public Func<SavePreview, Task<bool>> ConfirmSave { get; set; }

    private async Task<bool> ShowSavePreviewAsync(SavePreview preview)
    {
        var dialog = new SavePreviewViewModel(preview);
        await _host.ShowDialogAsync(new Views.SavePreviewDialog { DataContext = dialog }).ConfigureAwait(true);
        return dialog.Confirmed;
    }

    /// <summary>Place (PE-03): a saved part, a project open; the page takes it in hand (another module's command, D-70).</summary>
    /// <summary>Place (PE-03, D-100): a part of an open project; an unsaved one is saved first (<see cref="PlaceAsync"/>).</summary>
    public bool CanPlace => !IsSymbolMode && _host.Store is not null && (!Session.IsDirty || !IsReadOnly);

    /// <summary>The header's place button: *Place to try*, or *Save and place* while there are changes.</summary>
    public string PlaceText => Session.IsDirty ? LibraryStrings.ActionSaveAndPlace : LibraryStrings.ActionPlaceToTry;

    /// <summary>K-07: one symbol on its own; functions are not added or removed and nothing is placed.</summary>
    public bool IsSymbolMode => Session.Target is ISymbolSaveTarget;

    /// <summary>D-100 *Save and place* / *Create and place*: the changes saved first (checks, preview), then placed; nothing
    /// is placed when the save did not happen.</summary>
    public async Task PlaceAsync()
    {
        var changed = Session.IsDirty;
        if (!CanPlace || (changed && !await SaveAsync().ConfigureAwait(true)))
        {
            return;
        }

        await PartEditorOpening.PlaceAsync(_host, Session.Draft.Id, justSaved: changed).ConfigureAwait(true);
    }

    /// <summary>Save as / Duplicate to edit (PE-01, PE-03): the New part dialog as a copy of the draft (its functions are
    /// drawn by the same symbols, ADR 0023 §2); a symbol the New symbol dialog, started from it (CR-52 b).</summary>
    public Task SaveAsAsync() => IsSymbolMode
        ? PartEditorOpening.NewSymbolAsync(_host, copyOf: OwnSymbol)
        : PartEditorOpening.NewPartAsync(_host, copyOf: Session.Draft);

    /// <summary>Selects the component, a function or a pin (the tree, the tables and the canvas all come here).</summary>
    public void Select(EditorSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var role = selection.Role;
        if (selection.Kind == SelectionKind.Pin && role is null && selection.Pin is { } pin)
        {
            // A pin picked in the table: shown in the first function that draws it.
            role = Functions.FirstOrDefault(f => f.SymbolPinOf(pin) is not null)?.Role;
            selection = selection with { Role = role };
        }

        var functionChanged = role is not null && role != CurrentFunction?.Role;
        Selection = selection;
        if (functionChanged)
        {
            ShowFunction(role);
        }

        ApplySelection();
        if (functionChanged)
        {
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A click on the canvas with the select tool: a press and a release at one point.</summary>
    public void CanvasClicked(Point2 at, double tolerance)
    {
        PointerPressed(at, ToolModifiers.None, 1, tolerance);
        PointerReleased(at, ToolModifiers.None);
    }

    [RelayCommand]
    private void GoToFirstCheck()
    {
        ChecksRequested?.Invoke(this, EventArgs.Empty);
        if (Checks.Count > 0)
        {
            GoToCheck(Checks[0]);
        }
    }

    [RelayCommand]
    private void GoToCheck(CheckRow row)
    {
        if (row.Field is not { } field)
        {
            return;
        }

        if (field == "symbols" && Functions.Count > 0)
        {
            Select(EditorSelection.Function(Functions[0].Role));
        }
        else if (field == "pins" && Pins.Count > 0)
        {
            Select(EditorSelection.OfPin(Pins[0].Ref, null));
        }
        else
        {
            Select(EditorSelection.Component);
        }

        foreach (var section in VisibleSections.Where(s => s.Shows(field)))
        {
            section.IsExpanded = true; // D-99: a folded card opens for the field a check names
        }

        FocusRequested?.Invoke(this, field);
    }

    public void Dispose() => Session.Changed -= OnSessionChanged;

    partial void OnBarTextChanged(string? value) => OnPropertyChanged(nameof(HasBar));

    partial void OnDrawingChipChanged(string? value) => OnPropertyChanged(nameof(HasDrawingChip));

    [RelayCommand]
    private void SelectDrawing(DrawingCard? card)
    {
        if (card is not null)
        {
            Select(EditorSelection.Function(card.Role));
        }
    }

    [RelayCommand]
    private void ShowComponent() => Select(EditorSelection.Component);

    /// <summary>D-93: Pins, Links and Checks rows open their table below the canvas.</summary>
    [RelayCommand]
    private void ShowTable(string? index) =>
        TableRequested?.Invoke(this, int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var i) ? i : 0);

    [RelayCommand]
    private void AddDrawingFromSymbol() => Run("addsymbol");

    /// <summary>The card's menu (P9): the symbol that draws the function, in the symbol editor - a part has no drawing.</summary>
    [RelayCommand]
    private void OpenDrawing(DrawingCard? card)
    {
        if (card is not null && Functions.FirstOrDefault(f => f.Role == card.Role) is { Symbol: not null } function)
        {
            _host.RunCommand($"EDITSYMBOL {function.SymbolId}");
        }
    }

    [RelayCommand]
    private void RemoveDrawing(DrawingCard? card)
    {
        if (card is not null && !IsSymbolMode)
        {
            Session.Apply(FunctionEdits.Remove(card.Role));
        }
    }

    partial void OnShowSymbolPinsChanged(bool value) => Scene = ComponentScene.Build(CurrentFunction, Session.Draft, _host.Library.Catalog, value);

    partial void OnSelectedPinRowChanged(PinRow? value)
    {
        SelectedGridItem = value;
        if (!_syncing && value is not null)
        {
            Select(EditorSelection.OfPin(value.Ref, null));
        }
    }

    /// <summary>A message under the editor (a clipboard that could not be read).</summary>
    public void ShowError(string text) => Show(text, error: true);

    private void Show(string text, bool error)
    {
        Message = text;
        IsError = error;
        OnPropertyChanged(nameof(HasMessage));
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        Refresh();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        DirtyChanged?.Invoke(this, EventArgs.Empty);
        TitleChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh()
    {
        var part = Session.Draft;
        var hadFunction = CurrentFunction?.Role;
        Functions = ComponentFunctions.Of(Session.State, _lookup);
        if (Selection.Role is { } role && Functions.All(f => f.Role != role))
        {
            Selection = EditorSelection.Component;
        }

        if (Selection.Kind == SelectionKind.Pin && Selection.Pin is { } pin && !part.ConnectionPoints.Any(p => p.Id == pin.Port && p.Pins.Any(x => x.Id == pin.Pin)))
        {
            Selection = EditorSelection.Component;
        }

        // Items an undo or a delete took away are no longer held.
        if (!Selection.Items.IsEmpty && Functions.FirstOrDefault(f => f.Role == Selection.Role)?.Symbol is { } held
            && (Selection.Items.Primitives.Any(i => i >= held.Graphics.Count) || Selection.Items.Pins.Any(p => held.Pins.All(x => x.Id != p))
                || Selection.Items.Anchors.Any(a => held.Anchors.All(x => x.Name != a))))
        {
            Selection = Selection.Role is { } heldRole ? EditorSelection.Function(heldRole) : EditorSelection.Component;
        }

        ShowFunction(Selection.Role ?? CurrentFunction?.Role);
        RefreshTables(part);
        RefreshPoints();
        ApplySelection();
        foreach (var action in Actions)
        {
            action.Refresh();
        }

        Thumbnail = Functions.FirstOrDefault(f => f.Symbol is not null)?.Symbol is { } first ? Previews.Of(first)
            : part.ConnectionPoints.Any(p => p.Pins.Count > 0) ? Previews.Generated(part) : null;
        OnPropertyChanged(nameof(Thumbnail));
        OnPropertyChanged(nameof(Header));
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(Breadcrumb));
        OnPropertyChanged(nameof(RevisionText));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(HasErrors));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanPlace));
        OnPropertyChanged(nameof(PlaceText));
        if (hadFunction != CurrentFunction?.Role)
        {
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Puts the function's drawing on the canvas (the first one when <paramref name="role"/> is gone or null).</summary>
    private void ShowFunction(string? role)
    {
        CurrentFunction = Functions.FirstOrDefault(f => f.Role == role) ?? (Functions.Count > 0 ? Functions[0] : null);
        Scene = ComponentScene.Build(CurrentFunction, Session.Draft, _host.Library.Catalog, ShowSymbolPins);
        RefreshCards();

        if (_drawing.Tool is not null && !CanDraw)
        {
            SetTool(SelectTool);
        }

        UpdateBar();
    }

    /// <summary>CE-02 / D-86: what the canvas says over a function (P9: a preview of the symbol that draws it), or over nothing.</summary>
    private void UpdateBar()
    {
        BarActions.Clear();
        DrawingChip = null;
        var editable = !Session.IsReadOnly;
        switch (CurrentFunction)
        {
            case null:
                BarText = LibraryStrings.BarNoFunction;
                if (editable && !IsSymbolMode)
                {
                    BarActions.Add(new SectionAction(LibraryStrings.ActionAddFromSymbol, new RelayCommand(() => _ = AddFunctionFromSymbolAsync())));
                }

                break;
            case { Source: DrawingSource.Missing } f:
                BarText = LibraryStrings.Format(LibraryStrings.BarMissingSymbol, f.SymbolId.Value);
                break;
            case { } f when !IsSymbolMode:
                // P9 (ADR 0023 §2): a part has no drawing; its function is shown drawn by its symbol, edited in the symbol editor.
                BarText = null;
                DrawingChip = LibraryStrings.Format(LibraryStrings.ChipPreview, f.SymbolId.Value);
                break;
            case { Symbol: { Graphics.Count: 0, Pins.Count: 0 } }:
                BarText = LibraryStrings.BarNoDrawing;
                break;
            default:
                BarText = null;
                break;
        }
    }

    private void RefreshTables(Part part)
    {
        Checks.Clear();
        foreach (var check in Session.Checks)
        {
            Checks.Add(new CheckRow(check.Severity, check.Message, check.Field));
        }

        // D-98: the rows stay the same objects while the pins do (a cell keeps its focus); their values are read again.
        var refs = part.ConnectionPoints.SelectMany(port => port.Pins.Select(pin => new LocalPinRef(port.Id, pin.Id))).ToList();
        if (!refs.SequenceEqual(Pins.Select(r => r.Ref)))
        {
            Pins.Clear();
            foreach (var at in refs)
            {
                Pins.Add(new PinRow(at.Port, at.Pin, CommitCell));
            }
        }

        foreach (var row in Pins)
        {
            var pin = part.ConnectionPoints.First(p => p.Id == row.Port).Pins.First(x => x.Id == row.Pin);
            var drawn = Functions.FirstOrDefault(f => f.SymbolPinOf(row.Ref) is not null);
            row.Update(pin, drawn?.Role ?? LibraryStrings.NotDrawn, drawn?.SymbolPinOf(row.Ref) ?? "–", drawn is null);
        }

        RefreshGrid();

        Links.Clear();
        for (var i = 0; i < part.InternalLinks.Count; i++)
        {
            var link = part.InternalLinks[i];
            Links.Add(new LinkRow($"{link.A.Port}.{link.A.Pin}", $"{link.B.Port}.{link.B.Pin}", LinkKindName(link.Kind)) { Index = i });
        }

        OnPropertyChanged(nameof(PinsTabTitle));
        OnPropertyChanged(nameof(LinksTabTitle));
        OnPropertyChanged(nameof(ChecksTabTitle));
        RefreshChanges();
    }

    /// <summary>Shows the selection everywhere: Properties sections, the tree, the pin table and the canvas.</summary>
    private void ApplySelection()
    {
        var part = Session.Draft;
        var editable = !Session.IsReadOnly;
        VisibleSections.Clear();
        foreach (var section in Sections)
        {
            section.ShowSelection(Selection, Functions);
            section.Refresh(part, editable);
            if (section.AppliesTo(Selection))
            {
                VisibleSections.Add(section);
            }
        }

        _syncing = true;
        try
        {
            SelectedPinRow = Selection.Pin is { } pin ? Pins.FirstOrDefault(r => r.Ref == pin) : null;
        }
        finally
        {
            _syncing = false;
        }

        Interaction.ReplaceSelection(Owners(SelectedItems));
        PushSelectionToDrawing();
        OnPropertyChanged(nameof(CanDraw));
    }

    /// <summary>D-93: the cards follow the functions; the one on the canvas is selected.</summary>
    private void RefreshChanges()
    {
        var lines = new List<string>();
        if (!Session.IsNew && Session.IsDirty)
        {
            var diff = PartDiff.Compare(Session.Baseline, Session.Draft);
            if (diff.Added.Count > 0)
            {
                lines.Add(LibraryStrings.Format(LibraryStrings.ChangesPinsAdded, string.Join(", ", diff.Added.Select(p => p.Pin))));
            }

            if (diff.Removed.Count > 0)
            {
                lines.Add(LibraryStrings.Format(LibraryStrings.ChangesPinsRemoved, string.Join(", ", diff.Removed.Select(p => p.Pin))));
            }

            if (diff.Renamed.Count > 0)
            {
                lines.Add(LibraryStrings.Format(LibraryStrings.ChangesPinsRenamed, string.Join(", ", diff.Renamed.Select(r => r.From.Pin + " → " + r.To.Pin))));
            }
        }

        var steps = Session.ChangesSinceSave;
        lines.AddRange(steps);
        if (steps.Count == ChangeCount && lines.SequenceEqual(Changes))
        {
            return;
        }

        Changes = lines;
        ChangeCount = steps.Count;
        OnPropertyChanged(nameof(Changes));
        OnPropertyChanged(nameof(ChangeCount));
        OnPropertyChanged(nameof(HasNoChanges));
        OnPropertyChanged(nameof(ChangesTabTitle));
    }

    private void RefreshCards()
    {
        var editable = !Session.IsReadOnly;
        var cards = Functions.Select(f => new DrawingCard(f.Role, f.Symbol is { } symbol ? Previews.Of(symbol) : null, f.Source,
            f.Symbol?.Pins.Count ?? 0, f.UsedBy.Count + 1, editable)).ToList();
        if (!cards.Select(c => c.Key).SequenceEqual(DrawingCards.Select(c => c.Key)))
        {
            DrawingCards.Clear();
            foreach (var card in cards)
            {
                DrawingCards.Add(card);
            }
        }

        foreach (var card in DrawingCards)
        {
            card.IsSelected = card.Role == CurrentFunction?.Role;
        }
    }

    private static string LinkKindName(InternalLinkKind kind) => kind switch
    {
        InternalLinkKind.Short => LibraryStrings.LinkShort,
        InternalLinkKind.Fuse => LibraryStrings.LinkFuse,
        InternalLinkKind.Coil => LibraryStrings.LinkCoil,
        InternalLinkKind.ContactNO => LibraryStrings.LinkContactNO,
        InternalLinkKind.ContactNC => LibraryStrings.LinkContactNC,
        InternalLinkKind.Load => LibraryStrings.LinkLoad,
        _ => LibraryStrings.LinkOther,
    };
}
