// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Core;

namespace Dcad.App.Services;

/// <summary>Shows the pin picker (M5-T11); returns the accepted pin, or null when cancelled.</summary>
public interface IPinPickerDialogService
{
    Task<PinRef?> PickAsync(PinPickerViewModel viewModel);
}
