// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// DL-03: Wire properties dialog.
/// </summary>
public sealed partial class WirePropertiesDialog : Window
{
    private WirePropertiesViewModel? _viewModel;

    public WirePropertiesDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Applied -= OnApplied;
            }

            _viewModel = DataContext as WirePropertiesViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Applied += OnApplied;
            }
        };
    }

    private void OnApplied(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

