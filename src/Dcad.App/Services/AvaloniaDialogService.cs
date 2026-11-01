// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Dcad.App.Services;

/// <summary>The real <see cref="IDialogService"/>: a <see cref="Window"/> shown modally, owned by the main window.</summary>
/// <param name="settingsStore">Where a resizable dialog's size and position are remembered (SH-20); null remembers nothing.</param>
public sealed class AvaloniaDialogService(Settings.AppSettingsStore? settingsStore = null) : IDialogService
{
    /// <exception cref="ArgumentException"><paramref name="dialog"/> is not a window (a module bug, reported by
    /// <see cref="Plugins.UiHost.ShowDialogAsync"/>'s fault barrier rather than silently showing nothing).</exception>
    public Task ShowAsync(object dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (dialog is not Window window)
        {
            throw new ArgumentException($"A dialog must be a window, not {dialog.GetType().Name}.", nameof(dialog));
        }

        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
        {
            return Task.CompletedTask; // no main window (headless): nothing to show it over
        }

        if (settingsStore is not null)
        {
            DialogPlacement.Remember(window, settingsStore);
        }

        return window.ShowDialog(owner);
    }
}
