// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The NEWDEVICE dialog (M5-T6); closes itself once its <see cref="NewDeviceViewModel"/> has created the device.</summary>
public sealed partial class NewDeviceDialog : Window
{
    private NewDeviceViewModel? _viewModel;

    public NewDeviceDialog() => InitializeComponent();

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        SearchBox.Focus();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Created -= OnCreated;
        }

        _viewModel = DataContext as NewDeviceViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Created += OnCreated;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Created -= OnCreated;
        }
    }

    private void OnCreated(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
