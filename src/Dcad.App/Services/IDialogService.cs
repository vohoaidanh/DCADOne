// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Services;

/// <summary>Shows a module's or plugin's dialog modally over the main window (<see cref="Dcad.Sdk.Ui.IUiHost.ShowDialogAsync"/>).</summary>
public interface IDialogService
{
    /// <summary>Completes when <paramref name="dialog"/> (a window) closes.</summary>
    Task ShowAsync(object dialog);
}
