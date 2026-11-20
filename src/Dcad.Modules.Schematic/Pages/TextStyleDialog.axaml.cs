// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>The Format text dialog (CR-21): closes once the view model accepts; Cancel leaves the text as it was.</summary>
public sealed partial class TextStyleDialog : Window
{
    private TextStyleViewModel? _viewModel;

    public TextStyleDialog()
    {
        InitializeComponent();
        Opened += (_, _) => HeightBox.Focus();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Accepted -= OnAccepted;
            }

            _viewModel = DataContext as TextStyleViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Accepted += OnAccepted;
            }
        };
    }

    private void OnAccepted(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
