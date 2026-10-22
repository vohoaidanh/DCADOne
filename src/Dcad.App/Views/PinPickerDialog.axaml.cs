// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The pin picker dialog (M5-T11): closes when the view model accepts a pin; double-click accepts.</summary>
public sealed partial class PinPickerDialog : Window
{
    private PinPickerViewModel? _viewModel;

    public PinPickerDialog()
    {
        InitializeComponent();
        PinList.DoubleTapped += (_, _) => _viewModel?.AcceptCommand.Execute(null);
        Opened += (_, _) => FilterBox.Focus();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Accepted -= OnAccepted;
            }

            _viewModel = DataContext as PinPickerViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Accepted += OnAccepted;
            }
        };
    }

    private void OnAccepted(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
