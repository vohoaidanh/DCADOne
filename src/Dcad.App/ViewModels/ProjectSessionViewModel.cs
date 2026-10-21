// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.ViewModels;

/// <summary>
/// Project lifecycle (M5-T3): New/Open/Save/Save As, recent files, dirty tracking and the
/// unsaved-changes prompt. Wraps a <see cref="DocumentStore"/> (undo/redo already lives there);
/// this view model only tracks "does Current differ from what's on disk" and the open folder.
/// </summary>
public sealed partial class ProjectSessionViewModel : ObservableObject
{
    public const int MaxRecentProjects = 8;

    private readonly IProjectDialogService _dialogs;
    private readonly AppSettingsStore _settingsStore;
    private readonly ProjectStorage _storage;
    private readonly TimeProvider _time;
    private ProjectDocument? _savedBaseline;
    private Task<bool> _lastWrite = Task.FromResult(true);

    [ObservableProperty]
    private DocumentStore? _store;

    [ObservableProperty]
    private bool _isSaving;

    [ObservableProperty]
    private string? _projectFolder;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private string? _lastError;

    [ObservableProperty]
    private IReadOnlyList<string> _recentProjects;

    public ProjectSessionViewModel(
        IProjectDialogService dialogs,
        AppSettingsStore settingsStore,
        TimeProvider? timeProvider = null,
        InMemoryPartCatalog? library = null)
    {
        _dialogs = dialogs;
        _settingsStore = settingsStore;
        _time = timeProvider ?? TimeProvider.System;
        _storage = new ProjectStorage(_time);
        _recentProjects = settingsStore.Load().RecentProjects;
        Library = library ?? InMemoryPartCatalog.Empty;
    }

    /// <summary>The part library commands resolve against (project copies and built-in parts are always resolved first/last by <see cref="PartResolver"/>).</summary>
    public InMemoryPartCatalog Library { get; }

    /// <summary>The open project's display name, or a placeholder when none is open.</summary>
    public string ProjectName => Store?.Current.Meta.Name ?? "(no project)";

    public bool HasRecentProjects => RecentProjects.Count > 0;

    partial void OnRecentProjectsChanged(IReadOnlyList<string> value) => OnPropertyChanged(nameof(HasRecentProjects));

    public bool CanUndo => Store?.CanUndo ?? false;

    public bool CanRedo => Store?.CanRedo ?? false;

    public void Undo()
    {
        Store?.Undo();
    }

    public void Redo()
    {
        Store?.Redo();
    }

    [RelayCommand]
    private async Task NewProjectAsync()
    {
        if (!await ResolveUnsavedChangesAsync())
        {
            return;
        }

        var folder = await _dialogs.PickNewProjectFolderAsync();
        if (folder is null)
        {
            return;
        }

        var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var document = ProjectDocument.Create(string.IsNullOrEmpty(name) ? "Untitled" : name, _time.GetUtcNow());

        await WriteAsync(folder, document, onSaved: () =>
        {
            OpenDocument(document, folder);
            AddRecentProject(folder);
        });
    }

    [RelayCommand]
    private async Task OpenProjectAsync()
    {
        if (!await ResolveUnsavedChangesAsync())
        {
            return;
        }

        var folder = await _dialogs.PickOpenFolderAsync();
        if (folder is null)
        {
            return;
        }

        await OpenFolderAsync(folder);
    }

    [RelayCommand]
    private async Task OpenRecentAsync(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!await ResolveUnsavedChangesAsync())
        {
            return;
        }

        await OpenFolderAsync(folder);
    }

    [RelayCommand]
    private Task<bool> SaveProjectAsync() => SaveAsync();

    [RelayCommand]
    private async Task SaveProjectAsAsync()
    {
        if (Store is not { } store)
        {
            return;
        }

        var folder = await _dialogs.PickSaveAsFolderAsync();
        if (folder is null)
        {
            return;
        }

        var document = store.Current;
        await WriteAsync(folder, document, onSaved: () =>
        {
            if (ReferenceEquals(Store, store))
            {
                ProjectFolder = folder;
                MarkSaved(document);
                AddRecentProject(folder);
            }
        });
    }

    /// <summary>
    /// Call before discarding the open project (New, Open, closing the app): true means "proceed"
    /// (nothing was dirty, the user chose to discard, or the save succeeded); false means "cancel".
    /// Waits for a save still running in the background first, so the app never exits or swaps
    /// projects halfway through writing files.
    /// </summary>
    public async Task<bool> ResolveUnsavedChangesAsync()
    {
        await _lastWrite;
        if (!IsDirty)
        {
            return true;
        }

        var choice = await _dialogs.ConfirmUnsavedChangesAsync();
        return choice switch
        {
            UnsavedChangesChoice.Save => await SaveAsync(),
            UnsavedChangesChoice.Discard => true,
            _ => false,
        };
    }

    private async Task OpenFolderAsync(string folder)
    {
        try
        {
            var result = ProjectStorage.Load(folder);
            OpenDocument(result.Document, folder);
            AddRecentProject(folder);
        }
        // IOException/UnauthorizedAccessException cover OS-level failures reading the project's raw
        // files (locked by another process, permission denied, deleted out from under us) that
        // ProjectStorage.Load does not wrap - only the JSON/version/format problems it recognizes are
        // ProjectFormatException/ProjectVersionException. Anything in this list must not escape to the
        // caller: this runs off a fire-and-forget async RelayCommand, so an uncaught exception here
        // would surface as an unobserved task exception instead of a catchable one.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ProjectFormatException or ProjectVersionException)
        {
            LastError = ex.Message;
            RemoveRecentProject(folder);
        }

        await Task.CompletedTask;
    }

    private async Task<bool> SaveAsync()
    {
        if (Store is not { } store || ProjectFolder is not { } folder)
        {
            return false;
        }

        var document = store.Current;
        return await WriteAsync(folder, document, onSaved: () =>
        {
            if (ReferenceEquals(Store, store))
            {
                MarkSaved(document);
            }
        });
    }

    /// <summary>
    /// Writes <paramref name="document"/> on a background thread (a large project takes ~0.6 s, mostly
    /// the durable full backup of ProjectStorage, which must not freeze the UI). The document is an
    /// immutable snapshot, so editing can continue meanwhile. Writes are queued, never concurrent.
    /// <paramref name="onSaved"/> runs before the returned task completes, so anything awaiting the
    /// write (e.g. <see cref="ResolveUnsavedChangesAsync"/>) already sees the saved state.
    /// </summary>
    private Task<bool> WriteAsync(string folder, ProjectDocument document, Action onSaved)
    {
        var write = WriteAfterAsync(_lastWrite, folder, document, onSaved);
        _lastWrite = write;
        return write;
    }

    private async Task<bool> WriteAfterAsync(Task previous, string folder, ProjectDocument document, Action onSaved)
    {
        await previous;
        IsSaving = true;
        try
        {
            await Task.Run(() => _storage.Save(folder, document));
            onSaved();
            return true;
        }
        // Same reasoning as OpenFolderAsync: a locked/read-only/unreachable folder is an expected
        // user-facing failure, and this runs from fire-and-forget async commands.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = ex.Message;
            return false;
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>The saved snapshot becomes the baseline; edits made while the save was running keep the project dirty.</summary>
    private void MarkSaved(ProjectDocument saved)
    {
        _savedBaseline = saved;
        IsDirty = !Equals(saved, Store?.Current);
    }

    private void OpenDocument(ProjectDocument document, string folder)
    {
        if (Store is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        // PartResolver checks the project's embedded copies (ProjectDocument.LocalParts, ADR 0012)
        // before this catalog and built-in parts after it, so the library only has to supply parts the
        // project does not carry yet; AddDevice/UpdateDevice then embed them (UsedParts.Embed).
        var store = new DocumentStore(document, new CommandContext(Library));
        store.DocumentChanged += OnDocumentChanged;
        Store = store;
        ProjectFolder = folder;
        _savedBaseline = document;
        IsDirty = false;
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        IsDirty = !Equals(_savedBaseline, Store?.Current);
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    private void AddRecentProject(string folder)
    {
        var updated = new List<string> { folder };
        updated.AddRange(RecentProjects.Where(p => !string.Equals(p, folder, StringComparison.OrdinalIgnoreCase)));
        RecentProjects = updated.Take(MaxRecentProjects).ToList();
        PersistRecentProjects();
    }

    private void RemoveRecentProject(string folder)
    {
        if (!RecentProjects.Contains(folder))
        {
            return;
        }

        RecentProjects = RecentProjects.Where(p => !string.Equals(p, folder, StringComparison.OrdinalIgnoreCase)).ToList();
        PersistRecentProjects();
    }

    private void PersistRecentProjects()
    {
        var settings = _settingsStore.Load();
        _settingsStore.Save(settings with { RecentProjects = RecentProjects });
    }
}
