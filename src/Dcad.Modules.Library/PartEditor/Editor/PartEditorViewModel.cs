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
using Dcad.Core.Model;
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

    /// <summary>D-96: the calm chip over a drawing the part does not own (null over its own drawing).</summary>
    [ObservableProperty]
    private string? _drawingChip;

    /// <summary>D-96: the notice after a copy on write, with Undo; it goes with the next change.</summary>
    [ObservableProperty]
    private string? _notice;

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
        var context = new PartEditorContext(session, host.Library) { Lookup = _lookup };
        Sections = [.. PartEditorSections.All.Select(make => make(context))];
        Actions = PartEditorActions.All(this);
        Interaction = new InteractionState(new Viewport(Point2.Origin, Viewport.FullSizeZoom * 4, 800, 600));
        Session.Changed += OnSessionChanged;
        CopiedOnWrite += (_, text) => Notice = text;
        Refresh();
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

    /// <summary>D-93: the part's drawings as cards, in map order.</summary>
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

        RefreshMoveTargets();
    }

    /// <summary>D-97: the drawings the selected pin can move to - drawings only this part and one role draw, other than the
    /// one that draws it, when that one can give it up (<see cref="BoxDrawing.CanTakeMovedPins"/>). Read again when the
    /// selection or the draft changes, not on each get.</summary>
    public IReadOnlyList<SectionAction> MoveTargets { get; private set; } = [];

    public bool CanMovePin => MoveTargets.Count > 0;

    private void RefreshMoveTargets()
    {
        var state = Session.State;
        IReadOnlyList<SectionAction> targets = [];
        if (!IsReadOnly && !IsSymbolMode && SelectedGridItem is PinRow row
            && state.Part.SymbolMaps.FirstOrDefault(m => m.PinMap.Values.Contains(row.Ref)) is { } from
            && BoxDrawing.CanTakeMovedPins(state, from))
        {
            var pin = row.Ref;
            targets = [.. state.Part.SymbolMaps
                .Where(m => m.Role != from.Role && m.Symbol != from.Symbol && BoxDrawing.CanTakeMovedPins(state, m))
                .Select(m => new SectionAction(m.Role, new RelayCommand(() => MovePinTo(pin, m.Role))))];
        }

        if (targets.Count == 0 && MoveTargets.Count == 0)
        {
            return;
        }

        MoveTargets = targets;
        OnPropertyChanged(nameof(MoveTargets));
        OnPropertyChanged(nameof(CanMovePin));
    }

    /// <summary>D-97: the pin moved to another drawing (one step); that drawing is shown. Not through
    /// <see cref="ApplyDrawing"/>: that edits the drawing on the canvas and copies a drawing the part does not own, while
    /// this edits two drawings the part owns and only one role each draws (<see cref="BoxDrawing.CanTakeMovedPins"/>).</summary>
    public void MovePinTo(LocalPinRef pin, string role)
    {
        if (Session.Apply(BoxDrawing.MovePin(pin, role)))
        {
            Select(EditorSelection.Function(role));
        }
    }

    /// <summary>D-98: grouped only when the part has more than one drawing (one group says nothing).</summary>
    private void RefreshGrid()
    {
        var items = PinGrid.Items(Pins, PinFilter, GroupPinsByDrawing && Functions.Count > 1);
        if (!items.SequenceEqual(PinGridItems))
        {
            PinGridItems.Clear();
            foreach (var item in items)
            {
                PinGridItems.Add(item);
            }
        }

        SelectedGridItem = SelectedPinRow;
    }

    /// <summary>D-98: a cell of the grid was changed - one named edit, or the cell is read back with a message.</summary>
    private void CommitCell(PinRow row, string cell, string value)
    {
        if (PinCells.Edit(Session.Draft, row.Ref, cell, value) is { } edit && Session.Apply(edit))
        {
            return;
        }

        if (PinCells.Edit(Session.Draft, row.Ref, cell, value) is null)
        {
            Show(LibraryStrings.Format(LibraryStrings.CellInvalid, value), error: true);
        }

        Refresh(); // the cell shows the pin's value again
    }

    public ObservableCollection<LinkRow> Links { get; } = [];

    /// <summary>The bar's buttons (CE-02): draw a first function, edit a copy of a shared drawing.</summary>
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

    public bool HasNotice => !string.IsNullOrEmpty(Notice);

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
    public string Breadcrumb => string.Join("  ▸  ", Session.Target.Name, CategoryNames.Of(Session.Draft.Category), Session.Draft.Id.Value);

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

    /// <summary>The MPN, with ● while there are unsaved changes (PE-01).</summary>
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
        var text = LibraryStrings.Format(LibraryStrings.EditorSaved, saved.Mpn, saved.Revision, Session.Target.Name);
        if (result.SymbolCount > 0)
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

    public void Place() => _host.RunCommand($"PLACEPART {Session.Draft.Id}");

    /// <summary>D-100 *Save and place* / *Create and place*: the changes saved first (checks, preview), then placed; nothing
    /// is placed when the save did not happen.</summary>
    public async Task PlaceAsync()
    {
        if (!CanPlace || (Session.IsDirty && !await SaveAsync().ConfigureAwait(true)))
        {
            return;
        }

        Place();
        if (_host.Store?.Current.Sheets.Count > 0)
        {
            Browser.RecentlyUsed.For(_host.Settings).Record(Catalog.EntryKind.Part, Session.Draft.Id.Value);
        }
    }

    /// <summary>Save as / Duplicate to edit (PE-01, PE-03): the New part dialog as a copy of the draft.</summary>
    public Task SaveAsAsync() => IsSymbolMode
        ? Task.CompletedTask
        : PartEditorOpening.NewPartAsync(_host, copyOf: Session.Draft, copy => FunctionEdits.OwnCopies(copy, Functions, _lookup));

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

    /// <summary>Ctrl+V in the pin table (§5, K-04): rows from a datasheet or a spreadsheet, into the selected row's port.</summary>
    public void PastePins(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (edit, error) = PinEdits.Paste(TablePort(), text, ParseFunction);
        if (error is not null)
        {
            Show(error, error: true);
            return;
        }

        Session.Apply(edit!);
    }

    [RelayCommand]
    private void AddPins() => _host.Ask("ADDPINS", LibraryStrings.AskAddPins, answer =>
    {
        var words = answer.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var count = words.Length > 1 && int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 1;
        if (words.Length == 0 || PinEdits.Pattern(words[0], count) is not { Count: > 0 } ids)
        {
            return LibraryStrings.PatternInvalid;
        }

        Session.Apply(PinEdits.AddPins(TablePort(), ids));
        return null;
    });

    [RelayCommand]
    private void RenamePins() => _host.Ask("RENAMEPINS", LibraryStrings.AskRenamePins, answer =>
    {
        var parts = answer.Split('=', 2);
        if (parts.Length == 2 && parts[0].Length > 0)
        {
            Session.Apply(PinEdits.RenameAll(parts[0], parts[1]));
        }

        return null;
    });

    [RelayCommand]
    private void DeletePin()
    {
        if (SelectedPinRow is { } row)
        {
            Session.Apply(PinEdits.Delete([row.Ref]));
        }
    }

    [RelayCommand]
    private void RemoveLink(LinkRow? row)
    {
        if (row is not null)
        {
            Session.Apply(PinEdits.RemoveLink(row.Index));
        }
    }

    private string TablePort() =>
        SelectedPinRow?.Port ?? (Session.Draft.Ports.Count > 0 ? Session.Draft.Ports[0].Id : PinEdits.DefaultPort);

    /// <summary>A pasted function cell: the name in either language or the stored one (Signal, Power, Ground…).</summary>
    private static PinFunction? ParseFunction(string text) =>
        Enum.GetValues<PinFunction>().Cast<PinFunction?>().FirstOrDefault(f =>
            string.Equals(f.ToString(), text, StringComparison.OrdinalIgnoreCase)
            || string.Equals(PinSection.PinFunctionName(f!.Value), text, StringComparison.OrdinalIgnoreCase));

    public void Dispose() => Session.Changed -= OnSessionChanged;

    partial void OnBarTextChanged(string? value) => OnPropertyChanged(nameof(HasBar));

    partial void OnDrawingChipChanged(string? value) => OnPropertyChanged(nameof(HasDrawingChip));

    partial void OnNoticeChanged(string? value) => OnPropertyChanged(nameof(HasNotice));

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

    /// <summary>D-96: the notice's Undo takes back the edit and the copy it made (one step).</summary>
    [RelayCommand]
    private void UndoNotice()
    {
        Notice = null;
        Undo();
    }

    [RelayCommand]
    private void DismissNotice() => Notice = null;

    [RelayCommand]
    private void AddDrawingBlank() => Run("drawnew");

    [RelayCommand]
    private void AddDrawingFromSymbol() => Run("addsymbol");

    /// <summary>D-93 *Add drawing ▸ Generate a box*: a new drawing of its own, then the box of every pin on it.</summary>
    [RelayCommand]
    private void AddDrawingBox()
    {
        Run("drawnew");
        if (CurrentFunction is { CanDraw: true, Symbol: { Graphics.Count: 0, Pins.Count: 0 } })
        {
            GenerateBox();
        }
    }

    /// <summary>The card's menu (D-96): the part's own copy now, without an edit.</summary>
    [RelayCommand]
    private void CopyDrawing(DrawingCard? card)
    {
        if (card is not null && Functions.FirstOrDefault(f => f.Role == card.Role) is { CanDraw: false, Symbol: not null } function)
        {
            Session.Apply(FunctionEdits.CopyForThisPart(function, FunctionEdits.FreeSymbolId(Session.State, function.Role, _lookup)));
        }
    }

    /// <summary>The card's menu: *Edit the shared symbol* - on purpose, for every part that maps it (K-03).</summary>
    [RelayCommand]
    private void EditSharedDrawing(DrawingCard? card)
    {
        if (card is not null && Functions.FirstOrDefault(f => f.Role == card.Role) is { Source: DrawingSource.Shared } function)
        {
            Session.Apply(FunctionEdits.EditShared(function));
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

    partial void OnShowSymbolPinsChanged(bool value) => Scene = ComponentScene.Build(CurrentFunction, Session.Draft, value);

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
        Notice = null;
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

        if (Selection.Kind == SelectionKind.Pin && Selection.Pin is { } pin && !part.Ports.Any(p => p.Id == pin.Port && p.Pins.Any(x => x.Id == pin.Pin)))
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
        ApplySelection();
        foreach (var action in Actions)
        {
            action.Refresh();
        }

        Thumbnail = Functions.FirstOrDefault(f => f.Symbol is not null)?.Symbol is { } first ? Previews.Of(first)
            : part.Ports.Any(p => p.Pins.Count > 0) ? Previews.Generated(part) : null;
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
        RefreshMoveTargets();
        if (hadFunction != CurrentFunction?.Role)
        {
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Puts the function's drawing on the canvas (the first one when <paramref name="role"/> is gone or null).</summary>
    private void ShowFunction(string? role)
    {
        CurrentFunction = Functions.FirstOrDefault(f => f.Role == role) ?? (Functions.Count > 0 ? Functions[0] : null);
        Scene = ComponentScene.Build(CurrentFunction, Session.Draft, ShowSymbolPins);
        RefreshCards();

        if (_tool is not null && !CanDraw)
        {
            SetTool(SelectTool);
        }

        UpdateBar();
    }

    /// <summary>CE-02 / D-86: what the canvas says over a drawing it cannot draw on, or over nothing.</summary>
    private void UpdateBar()
    {
        BarActions.Clear();
        DrawingChip = null;
        var editable = !Session.IsReadOnly;
        switch (CurrentFunction)
        {
            case null when editable && !IsSymbolMode && Session.Draft.Ports.Sum(p => p.Pins.Count) is var count and > 0:
                // D-97: pins and no drawing - the pins are offered their drawings first.
                BarText = LibraryStrings.Format(LibraryStrings.BarPinsNoDrawing, count);
                BarActions.Add(new SectionAction(LibraryStrings.ActionDrawPinsOneBox, new RelayCommand(() => DrawPins(PinGrouping.OneBox))));
                if (BoxDrawing.Groups(Session.Draft, PinGrouping.ByIoGroup).Count is var groups and > 1)
                {
                    BarActions.Add(new SectionAction(LibraryStrings.Format(LibraryStrings.ActionDrawPinsByGroup, groups), new RelayCommand(() => DrawPins(PinGrouping.ByIoGroup))));
                }

                if (Session.Draft.Ports.Count(p => p.Pins.Count > 0) is var ports and > 1)
                {
                    BarActions.Add(new SectionAction(LibraryStrings.Format(LibraryStrings.ActionDrawPinsByPort, ports), new RelayCommand(() => DrawPins(PinGrouping.ByPort))));
                }

                BarActions.Add(new SectionAction(LibraryStrings.ActionAddFromSymbol, new RelayCommand(() => _ = AddFunctionFromSymbolAsync())));
                break;
            case null:
                BarText = LibraryStrings.BarNoFunction;
                if (editable)
                {
                    BarActions.Add(new SectionAction(LibraryStrings.ActionDrawNewFunction, new RelayCommand(DrawFirstFunction)));
                    BarActions.Add(new SectionAction(LibraryStrings.ActionAddFromSymbol, new RelayCommand(() => _ = AddFunctionFromSymbolAsync())));
                }

                break;
            case { Source: DrawingSource.Missing } f:
                BarText = LibraryStrings.Format(LibraryStrings.BarMissingSymbol, f.SymbolId.Value);
                break;
            case { CanDraw: false } f:
                // D-96: the normal case of a library drawing - a calm chip, the first edit copies it (no warning bar).
                BarText = null;
                if (editable)
                {
                    DrawingChip = f.Source == DrawingSource.Shared
                        ? LibraryStrings.Format(LibraryStrings.ChipShared, f.SymbolId.Value, f.UsedBy.Count + 1)
                        : LibraryStrings.Format(LibraryStrings.ChipLibrary, f.SymbolId.Value);
                }

                break;
            case { Symbol: { Graphics.Count: 0, Pins.Count: 0 } }:
                BarText = LibraryStrings.BarNoDrawing;
                break;
            default:
                BarText = null;
                break;
        }
    }

    /// <summary>D-97 *Draw N pins*: new own drawings of the part's pins - one box, one per I/O group or one per port -
    /// in one step; the first is shown.</summary>
    public void DrawPins(PinGrouping grouping)
    {
        if (Session.Apply(BoxDrawing.DrawGroups(grouping, (draft, role) => FunctionEdits.FreeSymbolId(draft, role, _lookup))) && Functions.Count > 0)
        {
            Select(EditorSelection.Function(Functions[0].Role));
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void DrawFirstFunction()
    {
        var part = Session.Draft;
        Session.Apply(FunctionEdits.DrawNew("symbol", FunctionEdits.FreeSymbolId(Session.State, "symbol", _lookup), string.IsNullOrWhiteSpace(part.Description) ? part.Mpn : part.Description));
    }

    private void RefreshTables(Part part)
    {
        Checks.Clear();
        foreach (var check in Session.Checks)
        {
            Checks.Add(new CheckRow(check.Severity, check.Message, check.Field));
        }

        // D-98: the rows stay the same objects while the pins do (a cell keeps its focus); their values are read again.
        var refs = part.Ports.SelectMany(port => port.Pins.Select(pin => new LocalPinRef(port.Id, pin.Id))).ToList();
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
            var pin = part.Ports.First(p => p.Id == row.Port).Pins.First(x => x.Id == row.Pin);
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
