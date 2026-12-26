// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.Core;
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

    /// <summary>CR-23, CR-24: what a new project starts with, kept in the settings file (the built-in defaults when it has none
    /// or it cannot be read).</summary>
    public NewProjectDefaults NewProjectDefaults
    {
        get
        {
            try
            {
                return _settingsStore.Load().NewProject?.ToDefaults() ?? NewProjectDefaults.BuiltIn;
            }
            catch (ArgumentException)
            {
                return NewProjectDefaults.BuiltIn; // a damaged list (two equal keys) never stops a new project
            }
        }

        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _settingsStore.TryUpdate(settings => settings with { NewProject = NewProjectSetting.Of(value) });
        }
    }

    private readonly IProjectDialogService _dialogs;
    private readonly AppSettingsStore _settingsStore;
    private readonly ProjectStorage _storage;
    private readonly TimeProvider _time;
    private readonly AutosaveStore _autosave;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer? _autosaveTimer;
    private ProjectDocument? _savedBaseline;
    private ProjectDocument? _lastAutosaved;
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
        IPartCatalog? library = null)
    {
        _dialogs = dialogs;
        _settingsStore = settingsStore;
        _time = timeProvider ?? TimeProvider.System;
        _storage = new ProjectStorage(_time);
        _autosave = new AutosaveStore(_time);
        var settings = settingsStore.Load();
        _recentProjects = settings.RecentProjects;
        Library = library ?? InMemoryPartCatalog.Empty;

        // Autosave (M5-T12, docs/07-ui-ux.md section 9): every AutosaveMinutes (0 = off), on the UI thread the
        // session was created on, since it reads the open project's state.
        _uiContext = SynchronizationContext.Current;
        AutosaveInterval = settings.AutosaveMinutes > 0 ? TimeSpan.FromMinutes(settings.AutosaveMinutes) : Timeout.InfiniteTimeSpan;
        if (settings.AutosaveMinutes > 0)
        {
            _autosaveTimer = _time.CreateTimer(_ => OnAutosaveTimer(), null, AutosaveInterval, AutosaveInterval);
        }
    }

    /// <summary>How often unsaved changes are autosaved to <c>.autosave/</c>; infinite when autosave is off.</summary>
    public TimeSpan AutosaveInterval { get; }

    /// <summary>Completes when every queued save/autosave has been written.</summary>
    public Task WaitForWritesAsync() => AfterAsync(_lastWrite);

    private void OnAutosaveTimer()
    {
        if (_uiContext is { } context)
        {
            context.Post(_ => BackgroundTask.Run(AutosaveAsync()), null);
        }
        else
        {
            BackgroundTask.Run(AutosaveAsync());
        }
    }

    /// <summary>
    /// Writes the open project's unsaved state to its <c>.autosave/</c> folder (never its own files), queued with the
    /// saves so the two never write at once. Nothing to do (false) when nothing is open, nothing is unsaved, or this
    /// state was autosaved already.
    /// </summary>
    public Task<bool> AutosaveAsync()
    {
        if (Store is not { } store || ProjectFolder is not { } folder || !IsDirty || ReferenceEquals(store.Current, _lastAutosaved))
        {
            return Task.FromResult(false);
        }

        var document = store.Current;
        _lastAutosaved = document;
        var write = AutosaveAfterAsync(_lastWrite, folder, document);
        _lastWrite = write;
        return write;
    }

    [SuppressMessage("Design", "CA1031", Justification = "Fault barrier: a failed write is reported, never left to poison the write queue.")]
    private async Task<bool> AutosaveAfterAsync(Task previous, string folder, ProjectDocument document)
    {
        await AfterAsync(previous);
        try
        {
            await Task.Run(() => _autosave.Write(folder, document));
            return true;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            LastError = Localization.Strings.Format(Localization.Strings.AutosaveFailed, ex.Message);
            if (ReferenceEquals(_lastAutosaved, document))
            {
                _lastAutosaved = null; // not written: the next timer tick tries this state again
            }

            return false;
        }
    }

    /// <summary>
    /// Waits for the previous queued write. Writes report their own failures and complete normally, so this normally
    /// just waits; it also swallows a failure, so no write, now or added later, can stop every following save, autosave
    /// and the wait on close (a faulted queue would otherwise rethrow its old exception forever).
    /// </summary>
    [SuppressMessage("Design", "CA1031", Justification = "The previous write already reported its failure.")]
    private static async Task AfterAsync(Task previous)
    {
        try
        {
            await previous;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
        }
    }

    /// <summary>
    /// At start-up (docs/07-ui-ux.md section 9): the first recent project that still has an autosave was left with
    /// unsaved changes (the app crashed or was killed) - offer to recover them. True when they were recovered.
    /// </summary>
    public async Task<bool> RecoverAfterCrashAsync()
    {
        foreach (var folder in RecentProjects.ToList())
        {
            if (Directory.Exists(folder) && AutosaveStore.TryLoad(folder) is { } snapshot)
            {
                return await OfferRecoveryAsync(folder, snapshot);
            }
        }

        return false;
    }

    /// <summary>Recover = open the project with the autosaved state as unsaved changes; Discard = delete the autosave; Later = keep it.</summary>
    private async Task<bool> OfferRecoveryAsync(string folder, AutosaveSnapshot snapshot)
    {
        var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        switch (await _dialogs.ConfirmRecoveryAsync(name, snapshot.SavedAt))
        {
            case RecoveryChoice.Recover:
                if (!string.Equals(ProjectFolder, folder, StringComparison.OrdinalIgnoreCase) && !await ResolveUnsavedChangesAsync())
                {
                    return false;
                }

                if (!string.Equals(ProjectFolder, folder, StringComparison.OrdinalIgnoreCase) && !LoadFolder(folder))
                {
                    return false;
                }

                OpenDocument(snapshot.Document, folder, baseline: _savedBaseline);
                _lastAutosaved = snapshot.Document;
                return true;
            case RecoveryChoice.Discard:
                AutosaveStore.Delete(folder);
                return false;
            default:
                return false;
        }
    }

    /// <summary>
    /// The part library commands resolve against (project copies and built-in parts are always resolved first/last by
    /// <see cref="PartResolver"/>): the library service's live catalog in the app (LB-02), one object whose content is
    /// swapped on reload.
    /// </summary>
    public IPartCatalog Library { get; }

    /// <summary>TB-13: the libraries' plot frames, where a new project's default frame may come from.</summary>
    public Func<IEnumerable<PlotFrame>>? LibraryFrames { get; init; }

    /// <summary>The open project's display name, or a placeholder when none is open.</summary>
    public string ProjectName => Store?.Current.Meta.Name ?? "(no project)";

    public bool HasRecentProjects => RecentProjects.Count > 0;

    partial void OnRecentProjectsChanged(IReadOnlyList<string> value) => OnPropertyChanged(nameof(HasRecentProjects));

    /// <summary>DP-G4: the undo steps of an open project are named in the UI language.</summary>
    partial void OnStoreChanged(DocumentStore? value)
    {
        if (value is not null)
        {
            value.Describe = Localization.UndoText.Of;
        }
    }

    public bool CanUndo => Store?.CanUndo ?? false;

    public bool CanRedo => Store?.CanRedo ?? false;

    /// <summary>What Undo would undo (SE-17: "Move 3 symbols"), or null.</summary>
    public string? UndoDescription => Store?.UndoDescription;

    /// <summary>What Redo would do again, or null.</summary>
    public string? RedoDescription => Store?.RedoDescription;

    public void Undo(int steps = 1)
    {
        Store?.Undo(steps);
    }

    public void Redo(int steps = 1)
    {
        Store?.Redo(steps);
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

        if (await ConfirmTargetFolderAsync(folder) is not { } replace)
        {
            return;
        }

        var document = NewProjectDefaults.ApplyTo(ProjectDocument.Create(ProjectNameFor(folder), _time.GetUtcNow()), LibraryFrames?.Invoke()); // CR-23, CR-24, TB-13
        document = WithFirstPage(document);

        await WriteAsync(folder, document, replace, onSaved: () =>
        {
            OpenDocument(document, folder);
            AddRecentProject(folder);
        });
    }

    /// <summary>A new project starts with page 1 on its default plot frame, so it opens on a page to draw on (usability run
    /// 2026-11-30: a project with no page opened on an empty Devices table and left the next step to be guessed).</summary>
    private ProjectDocument WithFirstPage(ProjectDocument document)
    {
        var page = new Sheet { Id = Dcad.Core.SheetId.New(), Number = 1, PlotFrameId = document.Settings.DefaultPlotFrameId };
        return new Dcad.Core.Commands.Sheets.AddSheet(page).Apply(document, new CommandContext(Library)).Document ?? document;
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

        var previousFolder = ProjectFolder;
        var replace = previousFolder is not null && SameFolder(previousFolder, folder)
            ? true // Save As onto the project's own folder is a plain save
            : await ConfirmTargetFolderAsync(folder);
        if (replace is null)
        {
            return;
        }

        var document = store.Current;
        await WriteAsync(folder, document, replace.Value, onSaved: () =>
        {
            if (previousFolder is not null && !SameFolder(previousFolder, folder))
            {
                AutosaveStore.Delete(previousFolder); // its unsaved changes now live, saved, in the new folder
            }

            if (ReferenceEquals(Store, store))
            {
                ProjectFolder = folder;
                MarkSaved(document);
                AddRecentProject(folder);
            }
        });
    }

    /// <summary>Asked before the project's own question: the shell's documents saved on their own (D-81).</summary>
    public Func<Task<bool>>? ResolveOtherDocumentsAsync { get; set; }

    /// <summary>
    /// Call before discarding the open project (New, Open, closing the app): true means "proceed"
    /// (nothing was dirty, the user chose to discard, or the save succeeded); false means "cancel".
    /// Waits for a save still running in the background first, so the app never exits or swaps
    /// projects halfway through writing files.
    /// </summary>
    public async Task<bool> ResolveUnsavedChangesAsync()
    {
        // The editor tabs saved on their own (D-81) are asked first; Cancel on any of them keeps everything open.
        if (ResolveOtherDocumentsAsync is { } others && !await others())
        {
            return false;
        }

        await AfterAsync(_lastWrite);
        if (!IsDirty)
        {
            DiscardAutosave(); // a stale one (e.g. changes undone back to the saved state)
            return true;
        }

        var choice = await _dialogs.ConfirmUnsavedChangesAsync();
        switch (choice)
        {
            case UnsavedChangesChoice.Save:
                return await SaveAsync();
            case UnsavedChangesChoice.Discard:
                DiscardAutosave();
                return true;
            default:
                return false;
        }
    }

    /// <summary>The open project's unsaved changes are being dropped (or there are none): its autosave must not be offered later.</summary>
    private void DiscardAutosave()
    {
        if (ProjectFolder is { } folder)
        {
            AutosaveStore.Delete(folder);
        }

        _lastAutosaved = null;
    }

    private async Task OpenFolderAsync(string folder)
    {
        if (LoadFolder(folder) && AutosaveStore.TryLoad(folder) is { } snapshot)
        {
            await OfferRecoveryAsync(folder, snapshot);
        }
    }

    /// <summary>Opens the saved project in <paramref name="folder"/>; false (with <see cref="LastError"/>) when it cannot be read.</summary>
    private bool LoadFolder(string folder)
    {
        LastError = null;
        try
        {
            var result = ProjectStorage.Load(folder);
            OpenDocument(result.Document, folder);
            AddRecentProject(folder);
            return true;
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
            return false;
        }
    }

    private async Task<bool> SaveAsync()
    {
        if (Store is not { } store || ProjectFolder is not { } folder)
        {
            return false;
        }

        var document = store.Current;
        return await WriteAsync(folder, document, replace: true, onSaved: () =>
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
    /// <param name="replace">True to update (or knowingly replace) the project in <paramref name="folder"/>; false to
    /// create a new one, which <see cref="ProjectStorage.Create"/> refuses if a project appeared there meanwhile.</param>
    private Task<bool> WriteAsync(string folder, ProjectDocument document, bool replace, Action onSaved)
    {
        var write = WriteAfterAsync(_lastWrite, folder, document, replace, onSaved);
        _lastWrite = write;
        return write;
    }

    [SuppressMessage("Design", "CA1031", Justification = "Fault barrier: a failed write is reported, never left to poison the write queue.")]
    private async Task<bool> WriteAfterAsync(Task previous, string folder, ProjectDocument document, bool replace, Action onSaved)
    {
        await AfterAsync(previous);
        LastError = null; // an equal message would raise no change: a failure repeated must read as a new one
        IsSaving = true;
        try
        {
            await Task.Run(() =>
            {
                if (replace)
                {
                    _storage.Save(folder, document);
                }
                else
                {
                    _storage.Create(folder, document);
                }

                AutosaveStore.Delete(folder); // saved: nothing left to recover
            });
            _lastAutosaved = null;
            onSaved();
            return true;
        }
        catch (ProjectExistsException)
        {
            LastError = Strings.ProjectExistsError; // a project appeared after the Replace check: nothing was written
            return false;
        }
        // Same reasoning as OpenFolderAsync: a locked/read-only/unreachable folder is an expected
        // user-facing failure, and this runs from fire-and-forget async commands. Anything unexpected (e.g. the
        // serializer's invariant guard) is reported the same way, and the project stays unsaved. The message is shown
        // as is: the shell's save-failed toast adds its own localized prefix.
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            LastError = ex.Message;
            return false;
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>
    /// Where New Project / Save As may write: false (create) for a folder without a project, true (replace) when the
    /// user confirms replacing the project already there, null when they keep it. Never overwrites silently.
    /// </summary>
    private async Task<bool?> ConfirmTargetFolderAsync(string folder)
    {
        if (!ProjectStorage.IsProject(folder))
        {
            return false;
        }

        var name = await Task.Run(() => ExistingProjectName(folder));
        return await _dialogs.ConfirmReplaceProjectAsync(folder, name) ? true : null;
    }

    /// <summary>The name of the project in <paramref name="folder"/>, or the folder name when it cannot be read.</summary>
    private static string ExistingProjectName(string folder)
    {
        try
        {
            return ProjectStorage.Load(folder).Document.Meta.Name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ProjectFormatException)
        {
            return ProjectNameFor(folder);
        }
    }

    /// <summary>A new project's name from its folder, without the conventional ".dcad" extension.</summary>
    public static string ProjectNameFor(string folder)
    {
        var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.Equals(Path.GetExtension(name), ".dcad", StringComparison.OrdinalIgnoreCase))
        {
            name = Path.GetFileNameWithoutExtension(name);
        }

        return string.IsNullOrWhiteSpace(name) ? "Untitled" : name;
    }

    /// <summary>Whether two paths name the same folder: case-insensitive only where the file system usually is
    /// (Windows, macOS), so on Linux "Proj" and "proj" stay two projects and Save As never replaces one unasked.</summary>
    private static bool SameFolder(string a, string b) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>The saved snapshot becomes the baseline; edits made while the save was running keep the project dirty.</summary>
    private void MarkSaved(ProjectDocument saved)
    {
        _savedBaseline = saved;
        IsDirty = !Equals(saved, Store?.Current);
    }

    /// <param name="baseline">What is on disk; defaults to <paramref name="document"/> (just loaded/saved). A recovered autosave passes the saved version, so it opens dirty.</param>
    private void OpenDocument(ProjectDocument document, string folder, ProjectDocument? baseline = null)
    {
        if (Store is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        // PartResolver checks the project's embedded copies (ProjectDocument.LocalParts, ADR 0012)
        // before this catalog and built-in parts after it, so the library only has to supply parts the
        // project does not carry yet; AddDevice/UpdateDevice then embed them (UsedParts.Embed).
        var undoLimit = Math.Max(1, _settingsStore.Load().UndoLimit);
        var store = new DocumentStore(document, new CommandContext(Library), undoLimit);
        store.DocumentChanged += OnDocumentChanged;
        Store = store;
        ProjectFolder = folder;
        _savedBaseline = baseline ?? document;
        _lastAutosaved = null;
        IsDirty = !Equals(_savedBaseline, document);
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoDescription));
        OnPropertyChanged(nameof(RedoDescription));
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        IsDirty = !Equals(_savedBaseline, Store?.Current);
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoDescription));
        OnPropertyChanged(nameof(RedoDescription));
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
        _settingsStore.TryUpdate(settings => settings with { RecentProjects = RecentProjects });
    }
}
