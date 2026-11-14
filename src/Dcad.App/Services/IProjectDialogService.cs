// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Services;

/// <summary>
/// UI interactions <see cref="ViewModels.ProjectSessionViewModel"/> needs but cannot perform itself
/// (folder pickers, the unsaved-changes prompt): kept behind an interface so the view model stays
/// testable without a real window. <see cref="AvaloniaProjectDialogService"/> is the real
/// implementation; tests supply a fake.
/// </summary>
public interface IProjectDialogService
{
    /// <summary>Asks for a new project's name and place; the folder to create it in, or null if cancelled.</summary>
    Task<string?> PickNewProjectFolderAsync();

    /// <summary>Picks an existing project's folder to open, or null if cancelled.</summary>
    Task<string?> PickOpenFolderAsync();

    /// <summary>Picks a destination folder for "Save As", or null if cancelled.</summary>
    Task<string?> PickSaveAsFolderAsync();

    /// <summary>Asks the user what to do about unsaved changes before discarding the current project.</summary>
    Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync();

    /// <summary>The same question for one document saved on its own (an editor tab, D-81): "Save changes to {0}?".</summary>
    Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync(string documentName) => ConfirmUnsavedChangesAsync();

    /// <summary>
    /// Asks whether New Project or Save As may replace the project <paramref name="projectName"/> that already lives in
    /// <paramref name="folder"/>. True only for an explicit Replace; the default (and Esc / Enter) keeps it.
    /// </summary>
    Task<bool> ConfirmReplaceProjectAsync(string folder, string projectName) => Task.FromResult(false);

    /// <summary>
    /// Asks whether to recover <paramref name="projectName"/>'s autosaved unsaved changes from <paramref name="savedAt"/>
    /// (M5-T12 crash recovery). The default keeps the autosave for later.
    /// </summary>
    Task<RecoveryChoice> ConfirmRecoveryAsync(string projectName, DateTimeOffset savedAt) => Task.FromResult(RecoveryChoice.Later);
}

public enum RecoveryChoice
{
    Recover,
    Discard,
    Later,
}

public enum UnsavedChangesChoice
{
    Save,
    Discard,
    Cancel,
}
