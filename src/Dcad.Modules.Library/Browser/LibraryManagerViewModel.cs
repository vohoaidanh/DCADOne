// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Browser.Arranging;
using Dcad.Modules.Library.Browser.Details;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.Sources;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// The Library Manager (LB-04, D-67): builds the regions over one <see cref="LibraryBrowserState"/> and is the only part
/// that talks to the host - the index follows the libraries and the project's own parts, a hidden tab catches up when
/// shown, and every way out goes through the Sdk: the library service (save, delete, copy), the project's store
/// (UpdateLocalPart, RemoveLocalPart, AddLocalPart - one undo step each), another module by command name (PLACEPART,
/// PLACESYM), New device, the shared selection.
/// </summary>
public sealed partial class LibraryManagerViewModel : ObservableObject, IVisibilityAware, IEditHistory, ISaveableDocument, IDisposable
{
    public const string PanesKey = "library.manager.panes";

    /// <summary>D-100: the list as a table (CR-42: the default) or cards, kept in the module's settings.</summary>
    public const string ViewKey = "library.manager.layout";

    private const string TreeShownKey = "library.manager.tree";

    private static readonly ProjectDocument NoProject = ProjectDocument.Create("library", DateTimeOffset.UnixEpoch);

    private readonly IUiHost _host;
    private DocumentStore? _store;
    private object? _indexedParts;
    private object? _indexedSymbols;
    private bool _stale;
    private bool _isShown = true;

    [ObservableProperty]
    private bool _isProblemsOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteQuestion), nameof(HasPendingDelete))]
    private LibraryEntry? _pendingDelete;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCopy))]
    private CopyViewModel? _copy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    private bool _isError;

    public LibraryManagerViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        State = new LibraryBrowserState(new Favourites(host.Settings), RecentlyUsed.For(host.Settings));
        Tree = new LibraryTreeViewModel(State);
        List = new LibraryListViewModel(State, Preview);
        Details = new EntryDetailsViewModel(State, Context, Preview, Save);
        Arranging = new SymbolArrangingViewModel(host.Library, State, Show);
        Panes = host.Settings.Get(PanesKey, new PaneWidths(280, 340));
        _isGallery = host.Settings.Read(ViewKey) == "cards";
        _isTreeShown = host.Settings.Read(TreeShownKey) != "hidden";
        Actions =
        [
            Action("place", LibraryStrings.ActionPlace, "Enter", CanPlace, Place),
            Action("newdevice", LibraryStrings.ActionNewDevice, null, e => _store is not null && e is { IsShadowed: false, Part: { } part } && PartKinds.IsDevice(part),
                e => _host.NewDevice(PartId.Parse(e.Id)), inToolbar: false),
            // PE-01: the part editor on this part in its source (read only for a read-only one: Duplicate to edit).
            Action("edit", LibraryStrings.ActionEditPart, "F2", e => e is { IsShadowed: false } && (e.Part is not null || e.Symbol is not null),
                e =>
                {
                    if (e.Symbol is { } symbol)
                    {
                        _host.OpenView(PartEditor.Editor.SymbolEditorDocumentKind.KindId, PartEditor.Editor.PartEditorOpening.SymbolKeyOf(e.SourceId, symbol.Id));
                    }
                    else
                    {
                        _host.OpenView(PartEditor.Editor.PartEditorDocumentKind.KindId, PartEditor.Editor.PartEditorOpening.KeyOf(e.SourceId, PartId.Parse(e.Id)));
                    }
                }),
            Action("newpart", LibraryStrings.ActionNewPart, "Ctrl+N", _ => true, entry => _ = PartEditor.Editor.PartEditorOpening.NewPartAsync(_host), inToolbar: false),
            Action("duplicate", LibraryStrings.ActionDuplicate, "Ctrl+Shift+D", e => e.Part is not null && CopyTargets(e, duplicate: true).Count > 0,
                e => OpenCopy(e, duplicate: true), kind: EntryKind.Part),
            // LB-30: the project's outdated parts and symbols (a project is open).
            // LB-31: a part made in the project goes to a library, and the project copy names it as its source.
            Action("promote", LibraryStrings.ActionPromote, null, e => _store is not null && e is { SourceId: LibraryIndex.ProjectId, Part.SourceLibrary: null } && CopyTargets(e, duplicate: false).Any(t => !t.IsProject),
                OpenPromote, inToolbar: false),
            // LB-32, LB-33: packages of a library (the selected entry's source) and back.
            Action("export", LibraryStrings.ActionExportPackage, null, _ => true, e => _host.RunCommand("LIBEXPORT " + e.SourceId), inToolbar: false),
            Action("import", LibraryStrings.ActionImportPackage, null, _ => true, _ => _host.RunCommand("LIBIMPORT"), inToolbar: false),
            Action("update", LibraryStrings.ActionUpdateFromLibrary, null, _ => _store is not null, _ => _host.RunCommand("UPDATEPARTS"), inToolbar: false),
            Action("copy", LibraryStrings.ActionCopy, null, e => e is { Part: not null, IsShadowed: false } && CopyTargets(e, duplicate: false).Count > 0,
                e => OpenCopy(e, duplicate: false), kind: EntryKind.Part),
            Action("delete", LibraryStrings.ActionDelete, "Delete", CanDelete, e => PendingDelete = e, kind: EntryKind.Part),
            Action("favourite", LibraryStrings.ToggleFavourite, "Ctrl+D", _ => true, State.Favourites.Toggle, inToolbar: false),
            Action("usedin", LibraryStrings.ActionUsedIn, null, e => e.Part is not null,
                _ => Details.SelectedSection = Details.Sections.FirstOrDefault(s => s.Id == "used"), inToolbar: false),
            // CR-41: where a symbol is listed.
            SymbolAction("movetogroup", LibraryStrings.ActionMoveToGroup, _ => Arranging.Targets.Count > 0, Arranging.OpenMove, inToolbar: true),
            SymbolAction("hide", LibraryStrings.ActionHide, Arranging.CanHide, s => Arranging.Hide(s, hidden: true)),
            SymbolAction("offer", LibraryStrings.ActionOffer, Arranging.CanOffer, s => Arranging.Hide(s, hidden: false)),
            SymbolAction("resetplace", LibraryStrings.ResetToDefault, Arranging.CanReset, Arranging.Reset, inToolbar: true),
        ];
        Arranging.ChangesChanged += (_, _) =>
        {
            RefreshActions();
            RefreshPages();
            DirtyChanged?.Invoke(this, EventArgs.Empty);
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        };
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(LibraryBrowserState.Selected) or nameof(LibraryBrowserState.Index))
            {
                RefreshActions();
            }

            if (e.PropertyName is nameof(LibraryBrowserState.Scope) or nameof(LibraryBrowserState.Kind))
            {
                RenameGroupCommand.NotifyCanExecuteChanged();
            }

            if (e.PropertyName is nameof(LibraryBrowserState.FavouritesOnly) or nameof(LibraryBrowserState.RecentOnly))
            {
                OnPropertyChanged(nameof(IsFiltered));
            }

            if (e.PropertyName is nameof(LibraryBrowserState.Index) or nameof(LibraryBrowserState.Kind))
            {
                OnPropertyChanged(nameof(SummaryText));
            }
        };
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(LibraryBrowserState.SearchText))
            {
                RefreshChips();
            }
            else if (e.PropertyName is nameof(LibraryBrowserState.Index) or nameof(LibraryBrowserState.Kind))
            {
                BuildChips();
            }
        };
        _host.Library.Changed += OnLibraryChanged;
        _host.StoreChanged += OnStoreChanged;
        Attach(_host.Store);
        Rebuild();
    }

    /// <summary>D-100, CR-17: the filter chips - needs attention and the statuses; the categories are the tree's.</summary>
    public System.Collections.ObjectModel.ObservableCollection<FilterChip> Chips { get; } = [];

    /// <summary>CR-42: the pane of libraries and groups; hidden, the list has its width.</summary>
    [ObservableProperty]
    private bool _isTreeShown;

    partial void OnIsTreeShownChanged(bool value) => _host.Settings.Write(TreeShownKey, value ? "shown" : "hidden");

    [RelayCommand]
    private void ToggleTree() => IsTreeShown = !IsTreeShown;

    /// <summary>CR-42: the tabs. *Symbol groups* is the Symbols tab while its groups are arranged (CR-41), not a page of its own.</summary>
    public bool IsSymbolsPage => IsSymbols && !Arranging.IsActive;

    public bool IsGroupsPage => Arranging.IsActive;

    [RelayCommand]
    private void ShowParts() => SetKind(EntryKind.Part);

    [RelayCommand]
    private void ShowSymbols()
    {
        if (Arranging.HasChanges)
        {
            Show(LibraryStrings.ArrangeSaveFirst, error: true);
        }
        else if (Arranging.IsActive)
        {
            Arranging.LeaveCommand.Execute(null);
        }
        else
        {
            SetKind(EntryKind.Symbol);
        }
    }

    [RelayCommand]
    private void ShowGroups()
    {
        SetKind(EntryKind.Symbol);
        Arranging.StartCommand.Execute(null);
    }

    /// <summary>CR-42: a group made inside the one chosen; arranging starts when it has not.</summary>
    [RelayCommand]
    private void AddGroup()
    {
        ShowGroups();
        Arranging.NewGroupCommand.Execute(null);
    }

    /// <summary>The names and the place of the group chosen on the left, in the inspector.</summary>
    [RelayCommand(CanExecute = nameof(CanRenameGroup))]
    private void RenameGroup()
    {
        ShowGroups();
        Arranging.ShowGroup(State.Scope.Category);
    }

    private bool CanRenameGroup() => IsSymbols && SymbolGroupId.TryParse(State.Scope.Category, out var group) && group != SymbolGroups.Other;

    /// <summary>The bottom bar: how the symbol groups differ from dcad's, how the parts stand.</summary>
    public string SummaryText
    {
        get
        {
            var shown = State.Index.Of(State.Kind).Where(e => !e.IsShadowed).ToList();
            return IsParts
                ? LibraryStrings.Format(LibraryStrings.SummaryParts, shown.Count, shown.Count(e => e.Status != EntryStatus.Complete))
                : LibraryStrings.Format(LibraryStrings.SummarySymbols, shown.Count(e => e.PlacedBy is not null),
                    State.Index.Arrangement.All.Keys.Count(g => !State.Index.ByDcad.All.ContainsKey(g)), shown.Count(e => e.IsHiddenInInsert));
        }
    }

    /// <summary>D-100: cards or rows.</summary>
    [ObservableProperty]
    private bool _isGallery;

    partial void OnIsGalleryChanged(bool value) => _host.Settings.Write(ViewKey, value ? "cards" : "list");

    [RelayCommand]
    private void ShowCards() => IsGallery = true;

    [RelayCommand]
    private void ShowList() => IsGallery = false;

    [RelayCommand]
    private void ToggleChip(FilterChip? chip)
    {
        if (chip is not null)
        {
            State.SearchText = FilterChips.Toggle(State.SearchText, chip, Chips);
        }
    }

    /// <summary>CR-17: no status chip is on - the *All* chip is.</summary>
    public bool IsAllStatus => Chips.All(c => !c.IsOn);

    /// <summary>CR-17 *All*: the status terms taken out of the search, the rest kept.</summary>
    [RelayCommand]
    private void ClearStatus()
    {
        foreach (var chip in Chips.Where(c => FilterChips.Holds(State.SearchText, c)).ToList())
        {
            State.SearchText = FilterChips.Toggle(State.SearchText, chip, Chips);
        }
    }

    /// <summary>CR-42: the filter button is lit - something is left out of the list by it.</summary>
    public bool IsFiltered => !IsAllStatus || State.FavouritesOnly || State.RecentOnly;

    [RelayCommand]
    private void ClearFilters()
    {
        ClearStatus();
        State.FavouritesOnly = false;
        State.RecentOnly = false;
    }

    private void BuildChips()
    {
        Chips.Clear();
        if (State.Kind == EntryKind.Symbol)
        {
            // CR-41: a symbol is always complete; what can differ is where it is listed.
            var shown = State.Index.Symbols.Where(s => !s.IsShadowed).ToList();
            Chips.Add(new FilterChip(LibraryStrings.Format(LibraryStrings.ChipMoved, shown.Count(s => s.PlacedBy is not null)), "is:moved", "status"));
            Chips.Add(new FilterChip(LibraryStrings.Format(LibraryStrings.ChipHidden, shown.Count(s => s.IsHiddenInInsert)), "is:hidden", "status"));
        }
        else
        {
            Chips.Add(new FilterChip(LibraryStrings.ChipComplete, "status:complete", "status", "ok"));
            Chips.Add(new FilterChip(LibraryStrings.ChipAttention, "is:attention", "status", "warn"));
            Chips.Add(new FilterChip(LibraryStrings.ChipPartial, "status:partial", "status", "warn"));
            Chips.Add(new FilterChip(LibraryStrings.ChipDraft, "status:draft", "status"));
        }

        RefreshChips();
    }

    private void RefreshChips()
    {
        foreach (var chip in Chips)
        {
            chip.IsOn = FilterChips.Holds(State.SearchText, chip);
        }

        OnPropertyChanged(nameof(IsAllStatus));
        OnPropertyChanged(nameof(IsFiltered));
    }

    public LibraryBrowserState State { get; }

    public LibraryTreeViewModel Tree { get; }

    public LibraryListViewModel List { get; }

    public EntryDetailsViewModel Details { get; }

    /// <summary>CR-41: the symbol groups, arranged.</summary>
    public SymbolArrangingViewModel Arranging { get; }

    public event EventHandler? DirtyChanged;

    /// <summary>CR-41: unsaved changes to the symbol groups; closing the tab asks about them.</summary>
    public bool IsDirty => Arranging.HasChanges;

    public event EventHandler? HistoryChanged;

    /// <summary>Undo, Redo and Ctrl+S are the page's while groups are arranged, else the project's.</summary>
    public bool IsEditing => Arranging.IsActive;

    public bool CanUndo => Arranging.CanUndo;

    public bool CanRedo => Arranging.CanRedo;

    public string? UndoDescription => Arranging.UndoText;

    public string? RedoDescription => Arranging.RedoText;

    public void Undo() => Arranging.UndoCommand.Execute(null);

    public void Redo() => Arranging.RedoCommand.Execute(null);

    public Task<bool> SaveAsync() => Task.FromResult(Arranging.TrySave());

    /// <summary>D-70: the one action table (LB-07).</summary>
    public IReadOnlyList<LibraryAction> Actions { get; }

    public IReadOnlyList<LibraryAction> ToolbarActions => [.. Actions.Where(a => a.InToolbar)];

    /// <summary>The toolbar's actions for the kind shown - Place and Edit are the bottom bar's (CR-42).</summary>
    public IReadOnlyList<LibraryAction> SecondaryActions => [.. ToolbarActions.Where(a => a != PlaceAction && a != EditAction && (a.Kind is null || a.Kind == State.Kind))];

    public IReadOnlyList<LibraryAction> MenuActions => [.. Actions.Where(a => a.InMenu && (a.Kind is null || a.Kind == State.Kind))];

    public LibraryAction PlaceAction => Actions[0];

    public LibraryAction ExportAction => Actions.Single(a => a.Id == "export");

    public LibraryAction ImportAction => Actions.Single(a => a.Id == "import");

    public LibraryAction MoveToGroupAction => Actions.Single(a => a.Id == "movetogroup");

    public LibraryAction ResetPlaceAction => Actions.Single(a => a.Id == "resetplace");

    public LibraryAction DuplicateAction => Actions.Single(a => a.Id == "duplicate");

    /// <summary>D-100: the detail pane's second primary action.</summary>
    public LibraryAction EditAction => Actions.Single(a => a.Id == "edit");

    /// <summary>The widths of the tree and the details (LB-04), kept in the module's settings.</summary>
    public PaneWidths Panes { get; private set; }

    public bool IsParts
    {
        get => State.Kind == EntryKind.Part;
        set => SetKind(value ? EntryKind.Part : EntryKind.Symbol);
    }

    public bool IsSymbols
    {
        get => State.Kind == EntryKind.Symbol;
        set => SetKind(value ? EntryKind.Symbol : EntryKind.Part);
    }

    public IReadOnlyList<LibraryProblem> Problems => _host.Library.Problems;

    public bool HasProblems => Problems.Count > 0;

    public string ProblemsText => HasProblems ? LibraryStrings.Format(LibraryStrings.ProblemsCount, Problems.Count) : LibraryStrings.HealthOk;

    public bool HasPendingDelete => PendingDelete is not null;

    public string DeleteQuestion => PendingDelete is not { } entry ? string.Empty
        : entry.SourceId == LibraryIndex.ProjectId ? LibraryStrings.Format(LibraryStrings.DeleteConfirmProject, entry.Title)
        : LibraryStrings.Format(LibraryStrings.DeleteConfirm, entry.Title, State.Index.SourceName(entry.SourceId));

    public bool HasCopy => Copy is not null;

    public bool HasMessage => Message is not null;

    /// <summary>The host says whether the tab is on screen; a hidden tab rebuilds once when shown again.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            if (value && _stale)
            {
                Rebuild();
            }
        }
    }

    public void SavePanes(PaneWidths widths)
    {
        ArgumentNullException.ThrowIfNull(widths);
        Panes = widths;
        _host.Settings.Set(PanesKey, widths);
    }

    public void Dispose()
    {
        _host.Library.Changed -= OnLibraryChanged;
        _host.StoreChanged -= OnStoreChanged;
        List.Dispose();
        Attach(null);
    }

    /// <summary>Reads the libraries and the project again.</summary>
    public void Rebuild()
    {
        _stale = false;
        var project = _store?.Current;
        _indexedParts = project?.LocalParts;
        _indexedSymbols = project?.LocalSymbols;
        State.Index = LibraryIndex.Build(_host.Library, project);
        Arranging.Rebase();
        OnPropertyChanged(nameof(Problems));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(ProblemsText));
    }

    [RelayCommand]
    private void ToggleFavouritesOnly() => State.FavouritesOnly = !State.FavouritesOnly;

    [RelayCommand]
    private void ToggleProblems() => IsProblemsOpen = !IsProblemsOpen;

    /// <summary>A source that cannot be read is said here, as LIBRELOAD says it - never thrown out of the button.</summary>
    [RelayCommand]
    private async Task ReloadAsync()
    {
        try
        {
            await _host.Library.ReloadAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Show(LibraryStrings.Format(LibraryStrings.ReloadFailed, ex.Message), error: true);
        }
    }

    [RelayCommand]
    private Task OpenSourcesAsync() => _host.ShowSettingsAsync(SourcesSettingsPage.PageId);

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (PendingDelete is not { Part: { } part } entry)
        {
            return;
        }

        PendingDelete = null;
        string? error;
        if (entry.SourceId == LibraryIndex.ProjectId)
        {
            error = _store is null ? LibraryStrings.NoProject : Errors(_store.Execute(new RemoveLocalPart(part.Id)));
        }
        else
        {
            var result = _host.Library.DeletePart(entry.SourceId, part.Id);
            error = result.Succeeded ? null : result.Error;
        }

        Show(error ?? LibraryStrings.Format(LibraryStrings.Deleted, entry.Title), error is not null);
    }

    [RelayCommand]
    private void CancelDelete() => PendingDelete = null;

    [RelayCommand]
    private void DismissMessage() => Message = null;

    private LibraryAction Action(string id, string label, string? gesture, Func<LibraryEntry, bool> canRun, Action<LibraryEntry> run,
        bool inToolbar = true, bool inMenu = true, EntryKind? kind = null) =>
        new(id, label, gesture, () => State.Selected, canRun, run, inToolbar, inMenu, kind);

    private LibraryAction SymbolAction(string id, string label, Func<LibrarySymbol, bool> canRun, Action<LibrarySymbol> run, bool inToolbar = false) =>
        new(id, label, null, () => State.Selected, e => e.Symbol is { } s && canRun(s), e => run(e.Symbol!), inToolbar, kind: EntryKind.Symbol);

    private void RefreshActions()
    {
        foreach (var action in Actions)
        {
            action.Refresh();
        }
    }

    /// <summary>D-100: what a card or row carries when it is dragged onto a page (the Sdk's <see cref="Dcad.Sdk.Ui.PlacementText"/>);
    /// null for what Place would refuse.</summary>
    public string? DragTextOf(EntryRowViewModel? row) => row?.Entry is not { } entry || !(CanPlace(entry) || (Arranging.IsActive && entry.Symbol is not null)) ? null
        : entry.Part is not null ? Dcad.Sdk.Ui.PlacementText.Of(PartId.Parse(entry.Id))
        : SymbolRef.TryParse(entry.Id, out var symbol) ? Dcad.Sdk.Ui.PlacementText.Of(symbol) : null;

    /// <summary>A drag that could not start is said like an action's message.</summary>
    public void DragFailed(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        Show(LibraryStrings.Format(LibraryStrings.PlaceDragFailed, error.Message), error: true);
    }

    private bool CanPlace(LibraryEntry entry) =>
        _store is not null && !entry.IsShadowed
        && (entry.Part is { } part ? PartKinds.IsDevice(part) : entry.Symbol is { Palette: true });

    /// <summary>Through the Schematic module's command by name (D-70), which brings the page back and puts it in hand.
    /// Counted as used once the command ran on a project that has a page to place on (PLACEPART opens one).</summary>
    private void Place(LibraryEntry entry)
    {
        _host.RunCommand((entry.Kind == EntryKind.Part ? "PLACEPART " : "PLACESYM ") + entry.Id);
        if (_store?.Current.Sheets.Count > 0)
        {
            State.Recent.Record(entry);
        }
    }

    /// <summary>D-100: a dragged card was dropped where it was taken (a page) - only then is it counted as used.</summary>
    public void Dropped(EntryRowViewModel? row)
    {
        if (row is not null && !Arranging.IsActive && DragTextOf(row) is not null)
        {
            State.Recent.Record(row.Entry);
        }
    }

    private bool CanDelete(LibraryEntry entry) => entry.Part is not null && DetailSections.CanEdit(entry, State.Index);

    private List<CopyTarget> CopyTargets(LibraryEntry entry, bool duplicate)
    {
        var targets = State.Index.Sources
            .Where(s => s is { Role: SourceRole.User, IsReadOnly: false, IsMissing: false })
            .Select(s => new CopyTarget(s.Id, s.Name, IsProject: false))
            .ToList();
        if (_store is not null)
        {
            targets.Add(new CopyTarget(LibraryIndex.ProjectId, LibraryStrings.ThisProject, IsProject: true));
        }

        return duplicate ? targets : [.. targets.Where(t => t.Id != entry.SourceId)];
    }

    private void OpenPromote(LibraryEntry entry) =>
        Copy = new CopyViewModel(
            entry,
            duplicate: false,
            State.Index.SourceName(entry.SourceId),
            [.. CopyTargets(entry, duplicate: false).Where(t => !t.IsProject)],
            (target, id) => State.Index.Parts.Any(p => p.Id == id && p.SourceId == target.Id),
            Promote,
            done =>
            {
                Copy = null;
                if (done is not null)
                {
                    Show(done, error: false);
                }
            },
            LibraryStrings.PromoteTitle);

    /// <summary>
    /// LB-31: the part (and the symbols it maps that only the project holds) saved to the library, then one project step
    /// "Promote {0}" naming that library as the source of the project copies. Null when done, else what went wrong.
    /// </summary>
    private string? Promote(CopyTarget target, Part part, bool symbols)
    {
        if (_store is not { } store)
        {
            return LibraryStrings.NoProject;
        }

        var drawnBy = SymbolResolver.References(store.Current, _host.Library.Catalog, part).ToHashSet();
        var own = store.Current.LocalSymbols.Values.Where(s => s.SourceLibrary is null && drawnBy.Contains(s.Id)).ToList();
        using (_host.Library.DeferReload())
        {
            foreach (var symbol in own)
            {
                var savedSymbol = _host.Library.SaveSymbol(target.Id, symbol);
                if (!savedSymbol.Succeeded)
                {
                    return savedSymbol.Error;
                }
            }

            var saved = _host.Library.SavePart(target.Id, part);
            if (!saved.Succeeded)
            {
                return saved.Error;
            }
        }

        IDocumentCommand[] commands =
        [
            .. own.Select(s => (IDocumentCommand)new AddLocalSymbol(s with { SourceLibrary = target.Id })),
            store.Current.LocalParts.ContainsKey(part.Id) ? new UpdateLocalPart(part with { SourceLibrary = target.Id }) : new AddLocalPart(part with { SourceLibrary = target.Id }),
        ];
        return Errors(store.Execute(new Transaction(LibraryStrings.Format(LibraryStrings.PromoteStep, part.Id.Value), commands)));
    }

    private void OpenCopy(LibraryEntry entry, bool duplicate) =>
        Copy = new CopyViewModel(
            entry,
            duplicate,
            State.Index.SourceName(entry.SourceId),
            CopyTargets(entry, duplicate),
            (target, id) => State.Index.Parts.Any(p => p.Id == id && p.SourceId == target.Id),
            CopyTo,
            done =>
            {
                Copy = null;
                if (done is not null)
                {
                    Show(done, error: false);
                }
            });

    /// <summary>LB-09: to a library with <c>SavePart</c> (and the symbols it maps that the target lacks), to the project with
    /// <c>AddLocalPart</c> (one undo step). Null when done, else what went wrong.</summary>
    private string? CopyTo(CopyTarget target, Part part, bool symbols)
    {
        if (target.IsProject)
        {
            return _store is null ? LibraryStrings.NoProject : Errors(_store.Execute(new AddLocalPart(part)));
        }

        using var once = _host.Library.DeferReload(); // the part and its symbols: one reload, not one per file
        var saved = _host.Library.SavePart(target.Id, part);
        if (!saved.Succeeded)
        {
            return saved.Error;
        }

        if (symbols)
        {
            foreach (var drawn in SymbolResolver.References(_host.Library.Catalog, part).Distinct())
            {
                if (_host.Library.SourceOf(drawn) != target.Id && _host.Library.Catalog.TryGetSymbol(drawn, out var symbol))
                {
                    var copied = _host.Library.SaveSymbol(target.Id, symbol);
                    if (!copied.Succeeded)
                    {
                        return copied.Error;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>D-68: the project's copy through <c>UpdateLocalPart</c> (one undo step), a library's through
    /// <c>SavePart</c>. Null when saved, else what went wrong.</summary>
    private string? Save(LibraryEntry entry, Part part)
    {
        if (entry.SourceId == LibraryIndex.ProjectId)
        {
            return _store is null ? LibraryStrings.NoProject : Errors(_store.Execute(new UpdateLocalPart(part)));
        }

        var result = _host.Library.SavePart(entry.SourceId, part);
        return result.Succeeded ? null : result.Error;
    }

    private static string? Errors(CommandResult result) =>
        result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));

    private void Show(string message, bool error)
    {
        Message = message;
        IsError = error;
    }

    private void SetKind(EntryKind kind)
    {
        if (State.Kind == kind)
        {
            return;
        }

        if (Arranging.HasChanges)
        {
            Show(LibraryStrings.ArrangeSaveFirst, error: true);
            OnPropertyChanged(nameof(IsParts));
            OnPropertyChanged(nameof(IsSymbols));
            return;
        }

        if (Arranging.IsActive)
        {
            Arranging.LeaveCommand.Execute(null);
        }

        State.Scope = LibraryScope.All;
        State.Kind = kind;
        RefreshPages();
        OnPropertyChanged(nameof(MenuActions));
        OnPropertyChanged(nameof(SecondaryActions));
    }

    private void RefreshPages()
    {
        OnPropertyChanged(nameof(IsParts));
        OnPropertyChanged(nameof(IsSymbols));
        OnPropertyChanged(nameof(IsSymbolsPage));
        OnPropertyChanged(nameof(IsGroupsPage));
    }

    private DetailContext Context() => new(State.Index, _store?.Current, _host.Library.Catalog, ShowDevices, Select);

    private SymbolDef? Preview(LibraryEntry entry) =>
        entry.Symbol is { } symbol ? Previews.Of(symbol)
        : entry.Part is { } part ? Previews.Of(part, _store?.Current ?? NoProject, _host.Library.Catalog)
        : null;

    private void ShowDevices(IReadOnlyCollection<DeviceId> devices)
    {
        _host.Selection.SelectEntities(devices, [], this);
        _host.RevealSelection();
    }

    private void Select(LibraryEntry entry)
    {
        SetKind(entry.Kind);
        if (State.Kind != entry.Kind)
        {
            return; // the groups have unsaved changes
        }

        State.SearchText = string.Empty;
        State.Scope = LibraryScope.All;
        State.Selected = entry;
    }

    private void Attach(DocumentStore? store)
    {
        if (_store is not null)
        {
            _store.DocumentChanged -= OnDocumentChanged;
        }

        _store = store;
        if (_store is not null)
        {
            _store.DocumentChanged += OnDocumentChanged;
        }
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        Attach(_host.Store);
        Refresh();
        RefreshActions();
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        Refresh();
        RefreshActions(); // a library may have become writable
    }

    /// <summary>A drawing edit leaves the project's own parts as they were (the same immutable maps): only where-used
    /// follows it.</summary>
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        var project = _store?.Current;
        if (!ReferenceEquals(project?.LocalParts, _indexedParts) || !ReferenceEquals(project?.LocalSymbols, _indexedSymbols))
        {
            Refresh();
        }
        else if (_isShown && Details.SelectedSection is UsedInSection && !Details.IsDirty)
        {
            Details.Refresh();
        }
    }

    private void Refresh()
    {
        if (_isShown)
        {
            Rebuild();
        }
        else
        {
            _stale = true;
        }
    }
}

/// <summary>The tree's and the details' widths in pixels.</summary>
public sealed record PaneWidths(double Tree, double Details);
