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

    [ObservableProperty]
    private StructureNode? _selectedNode;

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
        Refresh();
    }

    public event EventHandler? HistoryChanged;

    public event EventHandler? DirtyChanged;

    public event EventHandler? TitleChanged;

    /// <summary>A check was clicked: the view focuses the field with this key in the Properties pane.</summary>
    public event EventHandler<string>? FocusRequested;

    /// <summary>The drawing shown changed to another function: the view fits it (CE-03).</summary>
    public event EventHandler? FitRequested;

    public PartEditSession Session { get; }

    /// <summary>Every Properties section, in list order; <see cref="VisibleSections"/> are those of the selection.</summary>
    public IReadOnlyList<PartEditorSection> Sections { get; }

    public ObservableCollection<PartEditorSection> VisibleSections { get; } = [];

    public IReadOnlyList<PartEditorAction> Actions { get; }

    public ObservableCollection<CheckRow> Checks { get; } = [];

    public ObservableCollection<StructureNode> Structure { get; } = [];

    public ObservableCollection<FunctionTab> FunctionTabs { get; } = [];

    public ObservableCollection<PinRow> Pins { get; } = [];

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

    public bool IsReadOnly => Session.IsReadOnly;


    public string PinsTabTitle => $"{LibraryStrings.TabPins} {Pins.Count}";

    public string LinksTabTitle => $"{LibraryStrings.TabLinks} {Links.Count}";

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
    public bool CanPlace => !IsSymbolMode && !Session.IsDirty && _host.Store is not null;

    /// <summary>K-07: one symbol on its own; functions are not added or removed and nothing is placed.</summary>
    public bool IsSymbolMode => Session.Target is ISymbolSaveTarget;

    public void Place() => _host.RunCommand($"PLACEPART {Session.Draft.Id}");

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
    private void SelectFunctionTab(FunctionTab? tab)
    {
        if (tab is not null)
        {
            Select(EditorSelection.Function(tab.Role));
        }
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

    partial void OnShowSymbolPinsChanged(bool value) => Scene = ComponentScene.Build(CurrentFunction, Session.Draft, value);

    partial void OnSelectedNodeChanged(StructureNode? value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        switch (value.Kind)
        {
            case StructureKind.Function when value.Key is { } role:
                Select(EditorSelection.Function(role));
                break;
            case StructureKind.Component:
                Select(EditorSelection.Component);
                break;
        }
    }

    partial void OnSelectedPinRowChanged(PinRow? value)
    {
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
        var tabs = Functions.Select(f => (f.Role, Locked: !f.CanDraw)).ToList();
        if (!tabs.SequenceEqual(FunctionTabs.Select(t => (t.Role, Locked: t.IsLocked))))
        {
            FunctionTabs.Clear();
            foreach (var (tabRole, locked) in tabs)
            {
                FunctionTabs.Add(new FunctionTab(tabRole, locked));
            }
        }

        foreach (var tab in FunctionTabs)
        {
            tab.IsSelected = tab.Role == CurrentFunction?.Role;
        }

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
        var editable = !Session.IsReadOnly;
        switch (CurrentFunction)
        {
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
                BarText = LibraryStrings.Format(f.Source == DrawingSource.ReadOnly ? LibraryStrings.BarReadOnlySymbol : LibraryStrings.BarSharedSymbol,
                    f.SymbolId.Value, f.UsedBy.Count);
                if (editable)
                {
                    BarActions.Add(new SectionAction(LibraryStrings.ActionCopyForPart,
                        new RelayCommand(() => Session.Apply(FunctionEdits.CopyForThisPart(f, FunctionEdits.FreeSymbolId(Session.State, f.Role, _lookup))))));
                    if (f.Source == DrawingSource.Shared)
                    {
                        BarActions.Add(new SectionAction(LibraryStrings.Format(LibraryStrings.ActionEditShared, f.UsedBy.Count),
                            new RelayCommand(() => Session.Apply(FunctionEdits.EditShared(f)))));
                    }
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

        Pins.Clear();
        foreach (var port in part.Ports)
        {
            foreach (var pin in port.Pins)
            {
                var at = new LocalPinRef(port.Id, pin.Id);
                var drawn = Functions.FirstOrDefault(f => f.SymbolPinOf(at) is not null);
                Pins.Add(new PinRow(port.Id, pin.Id, pin.Name, PinSection.PinFunctionName(pin.Function),
                    pin.MaxCurrentA?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    pin.RecommendedCsaMm2?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    drawn?.Role ?? LibraryStrings.NotDrawn, drawn?.SymbolPinOf(at) ?? "–", drawn is null && Functions.Count > 0)
                {
                    Io = pin.Io is { } channel ? IoKinds.Code(channel.Kind) : string.Empty,
                    Channel = pin.Io?.ChannelName ?? string.Empty,
                });
            }
        }

        Links.Clear();
        for (var i = 0; i < part.InternalLinks.Count; i++)
        {
            var link = part.InternalLinks[i];
            Links.Add(new LinkRow($"{link.A.Port}.{link.A.Pin}", $"{link.B.Port}.{link.B.Pin}", LinkKindName(link.Kind)) { Index = i });
        }

        Structure.Clear();
        Structure.Add(new StructureNode(StructureKind.Component, string.IsNullOrWhiteSpace(part.Mpn) ? part.Id.Value : part.Mpn, part.Id.Value, "▣", 0));
        Structure.Add(new StructureNode(StructureKind.FunctionsHeader, LibraryStrings.StructureFunctions, Functions.Count.ToString(CultureInfo.InvariantCulture), "▾", 1));
        foreach (var function in Functions)
        {
            Structure.Add(new StructureNode(StructureKind.Function, function.Role, function.SymbolId.Id, function.CanDraw ? "✎" : "🔒", 2, function.Role));
        }

        Structure.Add(new StructureNode(StructureKind.PortsHeader, LibraryStrings.StructurePorts, part.Ports.Count.ToString(CultureInfo.InvariantCulture), "▾", 1));
        foreach (var port in part.Ports)
        {
            Structure.Add(new StructureNode(StructureKind.Port, port.Id, LibraryStrings.Format(LibraryStrings.PinCountDetail, port.Pins.Count), "◎", 2, port.Id));
        }

        Structure.Add(new StructureNode(StructureKind.Links, LibraryStrings.StructureLinks, Links.Count.ToString(CultureInfo.InvariantCulture), "⇄", 1));
        Structure.Add(new StructureNode(StructureKind.Checks, LibraryStrings.StructureChecks, Checks.Count.ToString(CultureInfo.InvariantCulture), Checks.Any(c => c.IsError) ? "✖" : Checks.Count > 0 ? "⚠" : "✓", 1));
        OnPropertyChanged(nameof(PinsTabTitle));
        OnPropertyChanged(nameof(LinksTabTitle));
        OnPropertyChanged(nameof(ChecksTabTitle));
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
            SelectedNode = Selection.Kind switch
            {
                SelectionKind.Component => Structure.FirstOrDefault(n => n.Kind == StructureKind.Component),
                SelectionKind.Function => Structure.FirstOrDefault(n => n.Kind == StructureKind.Function && n.Key == Selection.Role),
                _ => null,
            };
            SelectedPinRow = Selection.Pin is { } pin ? Pins.FirstOrDefault(r => r.Ref == pin) : null;
        }
        finally
        {
            _syncing = false;
        }

        Interaction.ReplaceSelection(Owners(SelectedItems));
        OnPropertyChanged(nameof(CanDraw));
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
