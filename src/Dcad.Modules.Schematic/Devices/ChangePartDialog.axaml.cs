// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>The Change part dialog; closes itself once its view model has changed the part.</summary>
public sealed partial class ChangePartDialog : Window
{
    private ChangePartViewModel? _viewModel;

    public ChangePartDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Applied -= OnApplied;
                _viewModel.AnotherPartRequested -= OnApplied;
            }

            _viewModel = DataContext as ChangePartViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Applied += OnApplied;
                _viewModel.AnotherPartRequested += OnApplied;
            }
        };
    }

    private void OnApplied(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
