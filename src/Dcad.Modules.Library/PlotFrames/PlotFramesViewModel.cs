// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>Which frames the page lists.</summary>
public enum PlotFrameFilter
{
    All,
    Project,
    Library,
    BuiltIn,
}

/// <summary>What a delete asks about.</summary>
public enum PlotFrameDeleteScope
{
    Library,
    Project,
}

/// <summary>
/// CR-34 T3: the page of frames (<c>PLOTFRAMES</c>) - every frame of the open project, the libraries and dcad as cards, with search
/// and filters, and New, Duplicate, Edit, Delete, Set as default, Import and Export. The decisions are in
/// <see cref="PlotFrameCatalog"/> and <see cref="PlotFrameOperations"/>; this keeps what is shown and what is chosen. It follows the
/// libraries and the open project, so what changes elsewhere shows here.
/// </summary>
public sealed partial class PlotFramesViewModel : ObservableObject, IVisibilityAware, IDisposable
{
    private readonly IUiHost _host;
    private readonly string _language;
    private DocumentStore? _store;
    private bool _isShown = true;
    private bool _stale;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAll), nameof(IsProjectOnly), nameof(IsLibraryOnly), nameof(IsBuiltInOnly))]
    private PlotFrameFilter _filter;

    [ObservableProperty]
    private PlotFrameCardViewModel? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    private bool _messageIsError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingDelete), nameof(DeleteQuestion))]
    private PlotFrameCardViewModel? _pendingDelete;

    private PlotFrameDeleteScope _pendingScope;

    public PlotFramesViewModel(IUiHost host, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _host.Library.Changed += OnSourcesChanged;
        _host.StoreChanged += OnStoreChanged;
        TitleBlocks = new TitleBlocks.TitleBlocksViewModel(host);
        Attach(_host.Store);
        Refresh();
    }

    /// <summary>CR-35 step 7: the Title blocks tab.</summary>
    public TitleBlocks.TitleBlocksViewModel TitleBlocks { get; }

    /// <summary>The tab shown: 0 plot frames, 1 title blocks.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (SetProperty(ref _selectedTab, value))
            {
                TitleBlocks.IsShown = _isShown && value == 1;
            }
        }
    }

    private int _selectedTab;

    public ObservableCollection<PlotFrameCardViewModel> Cards { get; } = [];

    public bool IsAll => Filter == PlotFrameFilter.All;

    public bool IsProjectOnly => Filter == PlotFrameFilter.Project;

    public bool IsLibraryOnly => Filter == PlotFrameFilter.Library;

    public bool IsBuiltInOnly => Filter == PlotFrameFilter.BuiltIn;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public bool HasPendingDelete => PendingDelete is not null;

    public bool HasSelection => Selected is not null;

    public bool IsEmpty => Cards.Count == 0;

    public bool CanImport => PlotFrameOperations.Targets(_host).Count > 0;

    public bool CanEdit => Selected is { } card && EditTarget(card.Entry) is not null;

    public bool CanDeleteFromLibrary => Selected is { Entry: { InLibrary: true, SourceId: { } source } } && WritableSourceIds().Contains(source);

    public bool CanRemoveFromProject => Selected is { Entry.InProject: true };

    public bool CanSetDefault => _host.Store is not null && Selected is { Entry.IsDefault: false };

    /// <summary>TB-13: the frame new projects start with (the built-in one when none was chosen).</summary>
    private string NewProjectFrame => _host.NewProjectDefaults.PlotFrameId ?? PlotFrameDefaults.A3LandscapeId;

    public bool CanUseForNewProjects => Selected is { } card && card.Id != NewProjectFrame;

    public bool CanUseLibraryVersion => _host.Store is not null && Selected is { Entry: { InProject: true, InLibrary: true, ProjectCopyDiffers: true } };

    public string DeleteQuestion => PendingDelete is not { } card ? string.Empty
        : _pendingScope == PlotFrameDeleteScope.Project
            ? PlotFrameStrings.Format(PlotFrameStrings.DeleteProjectQuestion, card.Name)
            : PlotFrameStrings.Format(PlotFrameStrings.DeleteLibraryQuestion, card.Name, card.SourceName);

    /// <summary>The name a file of the selected frame is suggested under.</summary>
    public string ExportFileName => (Selected?.Id ?? "frame").Replace('/', '-') + ".json";

    /// <summary>The shell tells the page when its tab is on screen; a change that came while it was hidden shows then.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (SetProperty(ref _isShown, value) && value && _stale)
            {
                Refresh();
            }

            TitleBlocks.IsShown = value && SelectedTab == 1;
        }
    }

    /// <summary>Reads the frames again and rebuilds the cards, keeping the selection.</summary>
    public void Refresh()
    {
        if (!_isShown)
        {
            _stale = true;
            return;
        }

        _stale = false;
        var keep = Selected?.Id;
        var entries = PlotFrameCatalog.Build(_host.Store?.Current, _host.Library.PlotFrames, _language);
        var shown = PlotFrameCatalog.Search(entries.Where(Passes), Search, _language);
        var preview = PlotFrameCardViewModel.PreviewData(_host);
        var sourceNames = _host.Library.Sources.ToDictionary(s => s.Id, s => s.Name, StringComparer.Ordinal);
        foreach (var old in Cards)
        {
            old.Dispose();
        }

        Cards.Clear();
        foreach (var entry in shown)
        {
            Cards.Add(new PlotFrameCardViewModel(entry, preview, _language, entry.SourceId is { } id && sourceNames.TryGetValue(id, out var name) ? name : entry.SourceId, entry.Id == NewProjectFrame));
        }

        Selected = Cards.FirstOrDefault(c => c.Id == keep);
        PendingDelete = null;
        OnPropertyChanged(nameof(IsEmpty));
        NotifyActions();
    }

    /// <summary>The file of the selected frame, for the view to write where the user chose; null when nothing is selected.</summary>
    public byte[]? ExportBytes() => Selected is { } card ? _host.Library.WritePlotFrameFile(card.Entry.Frame with { SourceLibrary = null }) : null;

    /// <summary>Tells the page a file was written (the view chose the place).</summary>
    public void Exported(string fileName)
    {
        if (Selected is { } card)
        {
            Say(PlotFrameStrings.Format(PlotFrameStrings.Exported, card.Id, fileName), error: false);
        }
    }

    /// <summary>Reads a frame file the view picked into the first place that takes it (a writable library, else the project).</summary>
    public void Import(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (FirstTarget() is not { } target)
        {
            Say(PlotFrameStrings.NoWritableLibrary, error: true);
            return;
        }

        var (frame, error) = PlotFrameOperations.Import(_host, file, target);
        if (frame is null)
        {
            Say(error ?? string.Empty, error: true);
            return;
        }

        Say(PlotFrameStrings.Format(PlotFrameStrings.Imported, frame.Id, target.Label), error: false);
        Refresh();
    }

    public void Dispose()
    {
        _host.Library.Changed -= OnSourcesChanged;
        _host.StoreChanged -= OnStoreChanged;
        TitleBlocks.Dispose();
        Attach(null);
        foreach (var card in Cards)
        {
            card.Dispose();
        }

        Cards.Clear();
    }

    [RelayCommand]
    private void ShowAll() => Filter = PlotFrameFilter.All;

    [RelayCommand]
    private void ShowProject() => Filter = PlotFrameFilter.Project;

    [RelayCommand]
    private void ShowLibrary() => Filter = PlotFrameFilter.Library;

    [RelayCommand]
    private void ShowBuiltIn() => Filter = PlotFrameFilter.BuiltIn;

    [RelayCommand]
    private async Task NewAsync()
    {
        var draft = PlotFrameDraft.Blank();
        draft.UsePaper("A3", PaperOrientation.Landscape);
        await PlotFrameFormViewModel.ShowAsync(_host, draft, isNew: true, fixedTarget: null).ConfigureAwait(true);
        Refresh();
    }

    [RelayCommand]
    private async Task DuplicateAsync()
    {
        if (Selected is not { } card)
        {
            return;
        }

        var draft = PlotFrameDraft.From(card.Entry.Frame);
        draft.Id = PlotFrameFormViewModel.SuggestId(card.Id.Replace('/', '-') + "-copy", FirstTarget(), card.Id + "-copy");
        draft.NameEn = draft.NameEn.Length > 0 ? draft.NameEn + PlotFrameStrings.NameCopyEn : string.Empty;
        draft.NameVi = draft.NameVi.Length > 0 ? draft.NameVi + PlotFrameStrings.NameCopyVi : string.Empty;
        await PlotFrameFormViewModel.ShowAsync(_host, draft, isNew: true, fixedTarget: null).ConfigureAwait(true);
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Design()
    {
        if (Selected is not { } card)
        {
            return;
        }

        if (EditTarget(card.Entry) is not { } target)
        {
            Say(PlotFrameStrings.EditBuiltIn, error: true);
            return;
        }

        PlotFrameEditorOpening.Open(_host, target, card.Id);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task EditAsync()
    {
        if (Selected is not { } card)
        {
            return;
        }

        if (EditTarget(card.Entry) is not { } target)
        {
            Say(PlotFrameStrings.EditBuiltIn, error: true);
            return;
        }

        // What is edited is the copy of the place it is saved to: the library's own file, or the project's copy - never the one for the other.
        await PlotFrameFormViewModel.ShowAsync(_host, PlotFrameDraft.From(PlotFrameOperations.EditedCopy(_host, card.Entry, target)), isNew: false, target).ConfigureAwait(true);
        Refresh();
    }

    [RelayCommand]
    private void DeleteFromLibrary()
    {
        if (CanDeleteFromLibrary)
        {
            Ask(PlotFrameDeleteScope.Library);
        }
    }

    [RelayCommand]
    private void RemoveFromProject()
    {
        if (CanRemoveFromProject)
        {
            Ask(PlotFrameDeleteScope.Project);
        }
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (PendingDelete is not { } card)
        {
            return;
        }

        var scope = _pendingScope;
        PendingDelete = null;
        var error = scope == PlotFrameDeleteScope.Project ? PlotFrameOperations.RemoveFromProject(_host, card.Entry) : PlotFrameOperations.DeleteFromLibrary(_host, card.Entry);
        Done(error, scope == PlotFrameDeleteScope.Project
            ? PlotFrameStrings.Format(PlotFrameStrings.RemovedProject, card.Id)
            : PlotFrameStrings.Format(PlotFrameStrings.DeletedLibrary, card.Id, card.SourceName));
    }

    [RelayCommand]
    private void CancelDelete() => PendingDelete = null;

    [RelayCommand]
    private void SetDefault()
    {
        if (Selected is { } card)
        {
            Done(PlotFrameOperations.SetDefault(_host, card.Entry), PlotFrameStrings.Format(PlotFrameStrings.DefaultDone, card.Id));
        }
    }

    /// <summary>TB-13: new projects start with the selected frame as their default (kept by the app, not the project).</summary>
    [RelayCommand]
    private void UseForNewProjects()
    {
        if (Selected is { } card && CanUseForNewProjects)
        {
            var id = card.Id;
            _host.NewProjectDefaults = _host.NewProjectDefaults with { PlotFrameId = id };
            Refresh();
            Say(PlotFrameStrings.Format(PlotFrameStrings.NewProjectDefaultDone, id), error: false);
        }
    }

    [RelayCommand]
    private void UseLibraryVersion()
    {
        if (Selected is { } card && CanUseLibraryVersion)
        {
            Done(PlotFrameOperations.UseLibraryVersion(_host, card.Entry), PlotFrameStrings.Format(PlotFrameStrings.UseLibraryDone, card.Id));
        }
    }

    partial void OnSearchChanged(string value) => Refresh();

    partial void OnFilterChanged(PlotFrameFilter value) => Refresh();

    partial void OnSelectedChanged(PlotFrameCardViewModel? value) => NotifyActions();

    private bool Passes(PlotFrameEntry entry) => Filter switch
    {
        PlotFrameFilter.Project => entry.InProject,
        PlotFrameFilter.Library => entry.InLibrary,
        PlotFrameFilter.BuiltIn => entry.IsShipped && !entry.InLibrary,
        _ => true,
    };

    /// <summary>Where an edit of the frame is saved: its writable library, else the project's own copy; null when it can be neither.</summary>
    private PlotFrameTarget? EditTarget(PlotFrameEntry entry)
    {
        if (entry is { InLibrary: true, SourceId: { } source } && _host.Library.Sources.FirstOrDefault(s => s.Id == source) is { ReadOnly: false } writable)
        {
            return new PlotFrameTarget(source, writable.Name);
        }

        return entry.InProject ? new PlotFrameTarget(null, PlotFrameStrings.FormThisProject) : null;
    }

    private PlotFrameTarget? FirstTarget() => PlotFrameOperations.Targets(_host) is [var first, ..] ? first : null;

    private HashSet<string> WritableSourceIds() => [.. PlotFrameCatalog.WritableSources(_host.Library.Sources).Select(s => s.Id)];

    private void Ask(PlotFrameDeleteScope scope)
    {
        _pendingScope = scope;
        PendingDelete = Selected;
        OnPropertyChanged(nameof(DeleteQuestion));
    }

    private void Done(string? error, string success)
    {
        if (error is not null)
        {
            Say(error, error: true);
            return;
        }

        Say(success, error: false);
        Refresh();
    }

    private void Say(string text, bool error)
    {
        Message = text;
        MessageIsError = error;
        _host.Report(text, error ? MessageSeverity.Warning : MessageSeverity.Success);
    }

    private void NotifyActions()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanDeleteFromLibrary));
        OnPropertyChanged(nameof(CanRemoveFromProject));
        OnPropertyChanged(nameof(CanSetDefault));
        OnPropertyChanged(nameof(CanUseForNewProjects));
        OnPropertyChanged(nameof(CanUseLibraryVersion));
        OnPropertyChanged(nameof(CanImport));
        OnPropertyChanged(nameof(ExportFileName));
        EditCommand.NotifyCanExecuteChanged();
    }

    private void OnSourcesChanged(object? sender, EventArgs e) => Refresh();

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        Attach(_host.Store);
        Refresh();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Refresh();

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
}
