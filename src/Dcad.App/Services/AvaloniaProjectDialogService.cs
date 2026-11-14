// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;

namespace Dcad.App.Services;

/// <summary>The real <see cref="IProjectDialogService"/>: a name and folder window for a new project, folder pickers via <see cref="IStorageProvider"/>, a custom window for the unsaved-changes prompt.</summary>
public sealed class AvaloniaProjectDialogService(AppSettingsStore settingsStore) : IProjectDialogService
{
    private static Window? MainWindow =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } ? window : null;

    public async Task<string?> PickNewProjectFolderAsync()
    {
        if (MainWindow is not { } owner)
        {
            return null;
        }

        var parent = NewProjectViewModel.DefaultParent(settingsStore.Load().RecentProjects);
        var dialog = new NewProjectDialog { DataContext = new NewProjectViewModel(parent) };
        return await dialog.ShowDialog<string?>(owner);
    }

    public Task<string?> PickOpenFolderAsync() => PickFolderAsync("Open Project");

    public Task<string?> PickSaveAsFolderAsync() => PickFolderAsync("Save Project As");

    public async Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync()
    {
        if (MainWindow is not { } owner)
        {
            return UnsavedChangesChoice.Cancel;
        }

        var dialog = new ConfirmDialog();
        return await dialog.ShowDialog<UnsavedChangesChoice>(owner);
    }

    public async Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync(string documentName)
    {
        if (MainWindow is not { } owner)
        {
            return UnsavedChangesChoice.Cancel;
        }

        var dialog = new ConfirmDialog(Strings.UnsavedDocumentMessage.Replace("{0}", documentName, StringComparison.Ordinal));
        return await dialog.ShowDialog<UnsavedChangesChoice>(owner);
    }

    public async Task<bool> ConfirmReplaceProjectAsync(string folder, string projectName) =>
        MainWindow is { } owner && await new ReplaceProjectDialog(folder, projectName).ShowDialog<bool>(owner);

    public async Task<RecoveryChoice> ConfirmRecoveryAsync(string projectName, DateTimeOffset savedAt)
    {
        if (MainWindow is not { } owner)
        {
            return RecoveryChoice.Later;
        }

        return await new RecoveryDialog(projectName, savedAt).ShowDialog<RecoveryChoice>(owner);
    }

    private static async Task<string?> PickFolderAsync(string title)
    {
        var provider = MainWindow?.StorageProvider;
        if (provider is null)
        {
            return null;
        }

        var folders = await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }
}
