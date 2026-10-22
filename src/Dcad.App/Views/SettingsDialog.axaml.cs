// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>Edit > Settings: one tab per registered settings page (M5-T13), built-in and plugin pages alike.</summary>
public sealed partial class SettingsDialog : Window
{
    public SettingsDialog()
        : this([])
    {
    }

    public SettingsDialog(IReadOnlyList<SettingsPageItem> pages)
    {
        InitializeComponent();
        Pages.ItemsSource = pages;
        Pages.SelectedIndex = pages.Count > 0 ? 0 : -1;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
