// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>The device picker (CR-20): closes when the view model accepts a device; double-click accepts, and Down moves from
/// the search box into the list.</summary>
public sealed partial class DevicePickerDialog : Window
{
    private DevicePickerViewModel? _viewModel;

    public DevicePickerDialog()
    {
        InitializeComponent();
        DeviceList.DoubleTapped += (_, _) => _viewModel?.AcceptCommand.Execute(null);
        Opened += (_, _) => FilterBox.Focus();
        FilterBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && DeviceList.ItemCount > 0)
            {
                DeviceList.Focus();
                e.Handled = true;
            }
        };
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Accepted -= OnAccepted;
            }

            _viewModel = DataContext as DevicePickerViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Accepted += OnAccepted;
            }
        };
    }

    private void OnAccepted(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
