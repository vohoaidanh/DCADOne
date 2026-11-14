// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Sources;

/// <summary>
/// Settings ▸ Libraries (LB-03, ST-10): the library sources in priority order, with add, create, remove, move, enable and
/// lock. Every change goes to <see cref="ILibraryService"/> at once (no OK); what the service says is shown in
/// <see cref="Message"/>. The rows follow <see cref="ILibraryService.Changed"/>.
/// </summary>
public sealed partial class SourcesViewModel : ObservableObject, IDisposable
{
    /// <summary>LB-01: the user source made at the first start, the one a reset keeps.</summary>
    public const string MyLibraryId = "user.local";

    private readonly ILibraryService _library;
    private readonly ISourcesShell? _shell;
    private bool _idTyped;
    private bool _settingId;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand), nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(OpenFolderCommand))]
    private SourceRowViewModel? _selectedRow;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private SourceRowViewModel? _pendingRemove;

    [ObservableProperty]
    private bool _isCreating;

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string _newId = string.Empty;

    [ObservableProperty]
    private string _newFolder = string.Empty;

    public SourcesViewModel(ILibraryService library, ISourcesShell? shell = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        _library = library;
        _shell = shell;
        _library.Changed += OnLibraryChanged;
        Refresh();
    }

    public ObservableCollection<SourceRowViewModel> Rows { get; } = [];

    public string RemoveQuestion => PendingRemove is { } row ? LibraryStrings.Format(LibraryStrings.RemoveConfirm, row.Name) : string.Empty;

    public void Dispose() => _library.Changed -= OnLibraryChanged;

    /// <summary>The rows again from the service, in its order, keeping the selected one by id.</summary>
    public void Refresh()
    {
        var keep = SelectedRow?.Id;
        var sources = _library.Sources;
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!sources.Any(s => s.Id == Rows[i].Id))
            {
                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < sources.Count; i++)
        {
            var at = IndexOf(sources[i].Id);
            if (at < 0)
            {
                Rows.Insert(i, new SourceRowViewModel(sources[i], this));
                continue;
            }

            if (at != i)
            {
                Rows.Move(at, i);
            }

            Rows[i].Update(sources[i]);
        }

        SelectedRow = Rows.FirstOrDefault(r => r.Id == keep);
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    internal void SetEnabled(SourceRowViewModel row, bool enabled) => Apply(_library.SetEnabled(row.Id, enabled));

    internal void SetReadOnly(SourceRowViewModel row, bool readOnly) => Apply(_library.SetReadOnly(row.Id, readOnly));

    /// <summary>The library id a name suggests: <c>user.</c> and the name in lower case, other characters as dashes.</summary>
    public static string SuggestId(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return "user." + Slug(name);
    }

    internal static string Slug(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                text.Append(char.ToLowerInvariant(c));
            }
            else if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark && text.Length > 0 && text[^1] != '-')
            {
                text.Append('-');
            }
        }

        var slug = text.ToString().Trim('-');
        return slug.Length > 0 ? slug : "library";
    }

    partial void OnPendingRemoveChanged(SourceRowViewModel? value) => OnPropertyChanged(nameof(RemoveQuestion));

    partial void OnNewNameChanged(string value)
    {
        if (!_idTyped)
        {
            _settingId = true;
            NewId = SuggestId(value);
            _settingId = false;
        }

        NewFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "dcad", Slug(value));
    }

    partial void OnNewIdChanged(string value) => _idTyped |= !_settingId;

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        if (_shell is null || await _shell.PickFolderAsync(LibraryStrings.PickFolderTitle).ConfigureAwait(true) is not { } folder)
        {
            return;
        }

        Apply(_library.AddSource(folder), LibraryStrings.Format(LibraryStrings.Added, Path.GetFileName(folder.TrimEnd('/', '\\'))));
    }

    [RelayCommand]
    private void StartCreate()
    {
        _idTyped = false;
        NewName = string.Empty;
        IsCreating = true;
    }

    [RelayCommand]
    private async Task PickNewFolderAsync()
    {
        if (_shell is not null && await _shell.PickFolderAsync(LibraryStrings.PickFolderTitle).ConfigureAwait(true) is { } folder)
        {
            NewFolder = folder;
        }
    }

    [RelayCommand]
    private void Create()
    {
        if (string.IsNullOrWhiteSpace(NewName))
        {
            Show(LibraryStrings.NameRequired, error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(NewFolder))
        {
            Show(LibraryStrings.FolderRequired, error: true);
            return;
        }

        if (Apply(_library.CreateSource(NewFolder.Trim(), NewId.Trim(), NewName.Trim()), LibraryStrings.Format(LibraryStrings.Created, NewName.Trim())))
        {
            IsCreating = false;
        }
    }

    [RelayCommand]
    private void CancelCreate() => IsCreating = false;

    private bool CanActOnUserRow() => SelectedRow is { IsUser: true };

    [RelayCommand(CanExecute = nameof(CanActOnUserRow))]
    private void Remove() => PendingRemove = SelectedRow;

    [RelayCommand]
    private void ConfirmRemove()
    {
        if (PendingRemove is { } row)
        {
            PendingRemove = null;
            Apply(_library.RemoveSource(row.Id), LibraryStrings.Format(LibraryStrings.Removed, row.Name));
        }
    }

    [RelayCommand]
    private void CancelRemove() => PendingRemove = null;

    private bool CanMoveUp() => SelectedRow is { IsUser: true } row && Rows.IndexOf(row) > 0;

    private bool CanMoveDown() => SelectedRow is { IsUser: true } row && Rows.IndexOf(row) is var i && i + 1 < Rows.Count && Rows[i + 1].IsUser;

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => Move(-1);

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => Move(+1);

    private bool CanOpenFolder() => SelectedRow is { IsBundled: false, IsMissing: false };

    [RelayCommand(CanExecute = nameof(CanOpenFolder))]
    private void OpenFolder()
    {
        if (SelectedRow is { } row)
        {
            _shell?.OpenFolder(row.Source.Path);
        }
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        try
        {
            await _library.ReloadAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Refresh();
            Show(LibraryStrings.Format(LibraryStrings.ReloadFailed, ex.Message), error: true);
            return;
        }

        Refresh();
        Show(LibraryStrings.Reloaded, error: false);
    }

    private void Move(int step)
    {
        if (SelectedRow is not { } row)
        {
            return;
        }

        var target = Rows.IndexOf(row) + step;
        if (target < 0 || target >= Rows.Count || !Rows[target].IsUser)
        {
            Show(LibraryStrings.CannotMove, error: true);
            return;
        }

        Apply(_library.MoveSource(row.Id, target));
    }

    /// <summary>Shows the service's answer (its error is already localized) and reads the rows again.</summary>
    private bool Apply(LibraryResult result, string? done = null)
    {
        Refresh();
        if (!result.Succeeded)
        {
            Show(result.Error ?? string.Empty, error: true);
            return false;
        }

        Show(done, error: false);
        return true;
    }

    private void Show(string? message, bool error)
    {
        Message = message;
        IsError = error;
    }

    private int IndexOf(string id)
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => Refresh();
}
