// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;

namespace Dcad.App.Services;

public sealed class AvaloniaPinPickerDialogService : IPinPickerDialogService
{
    public async Task<PinRef?> PickAsync(PinPickerViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
        {
            return null;
        }

        await new PinPickerDialog { DataContext = viewModel }.ShowDialog(owner);
        return viewModel.Result;
    }
}
