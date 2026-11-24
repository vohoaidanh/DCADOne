// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Templates;

/// <summary>Which templates the page lists.</summary>
public enum TemplateFilter
{
    All,
    Project,
    Library,
    BuiltIn,
}

/// <summary>What a delete asks about.</summary>
public enum TemplateDeleteScope
{
    Library,
    Project,
}

/// <summary>
/// CR-34 T3: the page of templates (<c>TEMPLATES</c>) - every template of the open project, the libraries and dcad as cards, with search
/// and filters, and New, Duplicate, Edit, Delete, Set as default, Import and Export. The decisions are in
/// <see cref="TemplateCatalog"/> and <see cref="TemplateOperations"/>; this keeps what is shown and what is chosen. It follows the
/// libraries and the open project, so what changes elsewhere shows here.
/// </summary>
public sealed partial class TemplatesViewModel : ObservableObject, IVisibilityAware, IDisposable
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
    private TemplateFilter _filter;

    [ObservableProperty]
    private TemplateCardViewModel? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    private bool _messageIsError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingDelete), nameof(DeleteQuestion))]
    private TemplateCardViewModel? _pendingDelete;

    private TemplateDeleteScope _pendingScope;

    public TemplatesViewModel(IUiHost host, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _host.Library.Changed += OnSourcesChanged;
        _host.StoreChanged += OnStoreChanged;
        Attach(_host.Store);
        Refresh();
    }

    public ObservableCollection<TemplateCardViewModel> Cards { get; } = [];

    public bool IsAll => Filter == TemplateFilter.All;

    public bool IsProjectOnly => Filter == TemplateFilter.Project;

    public bool IsLibraryOnly => Filter == TemplateFilter.Library;

    public bool IsBuiltInOnly => Filter == TemplateFilter.BuiltIn;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public bool HasPendingDelete => PendingDelete is not null;

    public bool HasSelection => Selected is not null;

    public bool IsEmpty => Cards.Count == 0;

    public bool CanImport => TemplateOperations.Targets(_host).Count > 0;

    public bool CanEdit => Selected is { } card && EditTarget(card.Entry) is not null;

    public bool CanDeleteFromLibrary => Selected is { Entry: { InLibrary: true, SourceId: { } source } } && WritableSourceIds().Contains(source);

    public bool CanRemoveFromProject => Selected is { Entry.InProject: true };

    public bool CanSetDefault => _host.Store is not null && Selected is { Entry.IsDefault: false };

    public bool CanUseLibraryVersion => _host.Store is not null && Selected is { Entry: { InProject: true, InLibrary: true, ProjectCopyDiffers: true } };

    public string DeleteQuestion => PendingDelete is not { } card ? string.Empty
        : _pendingScope == TemplateDeleteScope.Project
            ? TemplateStrings.Format(TemplateStrings.DeleteProjectQuestion, card.Name)
            : TemplateStrings.Format(TemplateStrings.DeleteLibraryQuestion, card.Name, card.SourceName);

    /// <summary>The name a file of the selected template is suggested under.</summary>
    public string ExportFileName => (Selected?.Id ?? "template").Replace('/', '-') + ".json";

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
        }
    }

    /// <summary>Reads the templates again and rebuilds the cards, keeping the selection.</summary>
    public void Refresh()
    {
        if (!_isShown)
        {
            _stale = true;
            return;
        }

        _stale = false;
        var keep = Selected?.Id;
        var entries = TemplateCatalog.Build(_host.Store?.Current, _host.Library.Templates, _language);
        var shown = TemplateCatalog.Search(entries.Where(Passes), Search, _language);
        var preview = TemplateCardViewModel.PreviewData(_host);
        var sourceNames = _host.Library.Sources.ToDictionary(s => s.Id, s => s.Name, StringComparer.Ordinal);
        foreach (var old in Cards)
        {
            old.Dispose();
        }

        Cards.Clear();
        foreach (var entry in shown)
        {
            Cards.Add(new TemplateCardViewModel(entry, preview, _language, entry.SourceId is { } id && sourceNames.TryGetValue(id, out var name) ? name : entry.SourceId));
        }

        Selected = Cards.FirstOrDefault(c => c.Id == keep);
        PendingDelete = null;
        OnPropertyChanged(nameof(IsEmpty));
        NotifyActions();
    }

    /// <summary>The file of the selected template, for the view to write where the user chose; null when nothing is selected.</summary>
    public byte[]? ExportBytes() => Selected is { } card ? _host.Library.WriteTemplateFile(card.Entry.Template with { SourceLibrary = null }) : null;

    /// <summary>Tells the page a file was written (the view chose the place).</summary>
    public void Exported(string fileName)
    {
        if (Selected is { } card)
        {
            Say(TemplateStrings.Format(TemplateStrings.Exported, card.Id, fileName), error: false);
        }
    }

    /// <summary>Reads a template file the view picked into the first place that takes it (a writable library, else the project).</summary>
    public void Import(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (FirstTarget() is not { } target)
        {
            Say(TemplateStrings.NoWritableLibrary, error: true);
            return;
        }

        var (template, error) = TemplateOperations.Import(_host, file, target);
        if (template is null)
        {
            Say(error ?? string.Empty, error: true);
            return;
        }

        Say(TemplateStrings.Format(TemplateStrings.Imported, template.Id, target.Label), error: false);
        Refresh();
    }

    public void Dispose()
    {
        _host.Library.Changed -= OnSourcesChanged;
        _host.StoreChanged -= OnStoreChanged;
        Attach(null);
        foreach (var card in Cards)
        {
            card.Dispose();
        }

        Cards.Clear();
    }

    [RelayCommand]
    private void ShowAll() => Filter = TemplateFilter.All;

    [RelayCommand]
    private void ShowProject() => Filter = TemplateFilter.Project;

    [RelayCommand]
    private void ShowLibrary() => Filter = TemplateFilter.Library;

    [RelayCommand]
    private void ShowBuiltIn() => Filter = TemplateFilter.BuiltIn;

    [RelayCommand]
    private async Task NewAsync()
    {
        var draft = TemplateDraft.Blank();
        draft.UsePaper("A3", PaperOrientation.Landscape);
        await TemplateFormViewModel.ShowAsync(_host, draft, isNew: true, fixedTarget: null).ConfigureAwait(true);
        Refresh();
    }

    [RelayCommand]
    private async Task DuplicateAsync()
    {
        if (Selected is not { } card)
        {
            return;
        }

        var draft = TemplateDraft.From(card.Entry.Template);
        draft.Id = TemplateFormViewModel.SuggestId(card.Id.Replace('/', '-') + "-copy", FirstTarget(), card.Id + "-copy");
        draft.NameEn = draft.NameEn.Length > 0 ? draft.NameEn + TemplateStrings.NameCopyEn : string.Empty;
        draft.NameVi = draft.NameVi.Length > 0 ? draft.NameVi + TemplateStrings.NameCopyVi : string.Empty;
        await TemplateFormViewModel.ShowAsync(_host, draft, isNew: true, fixedTarget: null).ConfigureAwait(true);
        Refresh();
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
            Say(TemplateStrings.EditBuiltIn, error: true);
            return;
        }

        // What is edited is the copy of the place it is saved to: the library's own file, or the project's copy - never the one for the other.
        await TemplateFormViewModel.ShowAsync(_host, TemplateDraft.From(TemplateOperations.EditedCopy(_host, card.Entry, target)), isNew: false, target).ConfigureAwait(true);
        Refresh();
    }

    [RelayCommand]
    private void DeleteFromLibrary()
    {
        if (CanDeleteFromLibrary)
        {
            Ask(TemplateDeleteScope.Library);
        }
    }

    [RelayCommand]
    private void RemoveFromProject()
    {
        if (CanRemoveFromProject)
        {
            Ask(TemplateDeleteScope.Project);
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
        var error = scope == TemplateDeleteScope.Project ? TemplateOperations.RemoveFromProject(_host, card.Entry) : TemplateOperations.DeleteFromLibrary(_host, card.Entry);
        Done(error, scope == TemplateDeleteScope.Project
            ? TemplateStrings.Format(TemplateStrings.RemovedProject, card.Id)
            : TemplateStrings.Format(TemplateStrings.DeletedLibrary, card.Id, card.SourceName));
    }

    [RelayCommand]
    private void CancelDelete() => PendingDelete = null;

    [RelayCommand]
    private void SetDefault()
    {
        if (Selected is { } card)
        {
            Done(TemplateOperations.SetDefault(_host, card.Entry), TemplateStrings.Format(TemplateStrings.DefaultDone, card.Id));
        }
    }

    [RelayCommand]
    private void UseLibraryVersion()
    {
        if (Selected is { } card && CanUseLibraryVersion)
        {
            Done(TemplateOperations.UseLibraryVersion(_host, card.Entry), TemplateStrings.Format(TemplateStrings.UseLibraryDone, card.Id));
        }
    }

    partial void OnSearchChanged(string value) => Refresh();

    partial void OnFilterChanged(TemplateFilter value) => Refresh();

    partial void OnSelectedChanged(TemplateCardViewModel? value) => NotifyActions();

    private bool Passes(TemplateEntry entry) => Filter switch
    {
        TemplateFilter.Project => entry.InProject,
        TemplateFilter.Library => entry.InLibrary,
        TemplateFilter.BuiltIn => entry.IsShipped && !entry.InLibrary,
        _ => true,
    };

    /// <summary>Where an edit of the template is saved: its writable library, else the project's own copy; null when it can be neither.</summary>
    private TemplateTarget? EditTarget(TemplateEntry entry)
    {
        if (entry is { InLibrary: true, SourceId: { } source } && _host.Library.Sources.FirstOrDefault(s => s.Id == source) is { ReadOnly: false } writable)
        {
            return new TemplateTarget(source, writable.Name);
        }

        return entry.InProject ? new TemplateTarget(null, TemplateStrings.FormThisProject) : null;
    }

    private TemplateTarget? FirstTarget() => TemplateOperations.Targets(_host) is [var first, ..] ? first : null;

    private HashSet<string> WritableSourceIds() => [.. TemplateCatalog.WritableSources(_host.Library.Sources).Select(s => s.Id)];

    private void Ask(TemplateDeleteScope scope)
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
