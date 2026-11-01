// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Dcad.App.ViewModels;
using Dcad.App.Views;

namespace Dcad.App.Services;

/// <summary>The real <see cref="INewDeviceDialogService"/>: a modal <see cref="NewDeviceDialog"/> owned by the main window.</summary>
/// <param name="settingsStore">Where the dialog's size and position are remembered (SH-20); null remembers nothing.</param>
public sealed class AvaloniaNewDeviceDialogService(Settings.AppSettingsStore? settingsStore = null) : INewDeviceDialogService
{
    public async Task ShowAsync(NewDeviceViewModel viewModel)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
        {
            return;
        }

        var dialog = new NewDeviceDialog { DataContext = viewModel };
        if (settingsStore is not null)
        {
            DialogPlacement.Remember(dialog, settingsStore);
        }

        await dialog.ShowDialog(owner);
    }
}
