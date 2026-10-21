// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;

namespace Dcad.App.Services;

/// <summary>Shows the NEWDEVICE dialog for a view model; completes when the dialog closes (created or cancelled).</summary>
public interface INewDeviceDialogService
{
    Task ShowAsync(NewDeviceViewModel viewModel);
}
