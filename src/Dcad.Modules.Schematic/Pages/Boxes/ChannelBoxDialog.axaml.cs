// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages.Boxes;

/// <summary>CR-50: the channel dialog; Space or a double click on a channel puts it in the box or takes it out.</summary>
public sealed partial class ChannelBoxDialog : Window
{
    private ChannelBoxViewModel? _viewModel;

    public ChannelBoxDialog()
    {
        InitializeComponent();
        Opened += (_, _) => FilterBox.Focus();
        ChannelList.DoubleTapped += (_, _) => Toggle();
        ChannelList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Space)
            {
                Toggle();
                e.Handled = true;
            }
        };
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Accepted -= OnAccepted;
            }

            _viewModel = DataContext as ChannelBoxViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Accepted += OnAccepted;
            }
        };
    }

    private void Toggle()
    {
        if (ChannelList.SelectedItem is ChannelRow { CanChoose: true } row)
        {
            row.IsInBox = !row.IsInBox;
        }
    }

    private void OnAccepted(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
