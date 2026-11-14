// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Browser.Details;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.Sources;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// The Library Manager (LB-04, D-67): builds the regions over one <see cref="LibraryBrowserState"/> and is the only part
/// that talks to the host - the index follows the libraries and the project's own parts, a hidden tab catches up when
/// shown, and the ways out (show devices, settings) go through the Sdk.
/// </summary>
public sealed partial class LibraryManagerViewModel : ObservableObject, IVisibilityAware, IDisposable
{
    public const string PanesKey = "library.manager.panes";

    private static readonly ProjectDocument NoProject = ProjectDocument.Create("library", DateTimeOffset.UnixEpoch);

    private readonly IUiHost _host;
    private DocumentStore? _store;
    private object? _indexedParts;
    private object? _indexedSymbols;
    private bool _stale;
    private bool _isShown = true;

    [ObservableProperty]
    private bool _isProblemsOpen;

    public LibraryManagerViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        State = new LibraryBrowserState(new Favourites(host.Settings));
        Tree = new LibraryTreeViewModel(State);
        List = new LibraryListViewModel(State, Preview);
        Details = new EntryDetailsViewModel(State, Context, Preview);
        Panes = host.Settings.Get(PanesKey, new PaneWidths(250, 340));
        _host.Library.Changed += OnLibraryChanged;
        _host.StoreChanged += OnStoreChanged;
        Attach(_host.Store);
        Rebuild();
    }

    public LibraryBrowserState State { get; }

    public LibraryTreeViewModel Tree { get; }

    public LibraryListViewModel List { get; }

    public EntryDetailsViewModel Details { get; }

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

    public string ProblemsText => LibraryStrings.Format(LibraryStrings.ProblemsCount, Problems.Count);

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
        OnPropertyChanged(nameof(Problems));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(ProblemsText));
    }

    [RelayCommand]
    private void ToggleFavouritesOnly() => State.FavouritesOnly = !State.FavouritesOnly;

    [RelayCommand]
    private void ToggleProblems() => IsProblemsOpen = !IsProblemsOpen;

    [RelayCommand]
    private Task ReloadAsync() => _host.Library.ReloadAsync();

    [RelayCommand]
    private Task OpenSourcesAsync() => _host.ShowSettingsAsync(SourcesSettingsPage.PageId);

    private void SetKind(EntryKind kind)
    {
        if (State.Kind == kind)
        {
            return;
        }

        State.Scope = LibraryScope.All;
        State.Kind = kind;
        OnPropertyChanged(nameof(IsParts));
        OnPropertyChanged(nameof(IsSymbols));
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
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>A drawing edit leaves the project's own parts as they were (the same immutable maps): only where-used
    /// follows it.</summary>
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        var project = _store?.Current;
        if (!ReferenceEquals(project?.LocalParts, _indexedParts) || !ReferenceEquals(project?.LocalSymbols, _indexedSymbols))
        {
            Refresh();
        }
        else if (_isShown && Details.SelectedSection is UsedInSection)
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
