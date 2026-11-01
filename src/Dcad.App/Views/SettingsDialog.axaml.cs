// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.App.Views;

/// <summary>File ▸ Settings (SH-21) over a <see cref="ViewModels.SettingsDialogViewModel"/>; the window's owner disposes
/// the view model once it closes.</summary>
public sealed partial class SettingsDialog : Window
{
    public SettingsDialog() => InitializeComponent();

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
