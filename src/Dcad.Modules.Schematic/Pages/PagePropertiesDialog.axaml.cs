// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Dialog for viewing and editing page properties (PG-04, SR-PAGE-08).</summary>
public sealed partial class PagePropertiesDialog : Window
{
    private PagePropertiesViewModel? _viewModel;

    public PagePropertiesDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Applied -= OnApplied;
            }

            _viewModel = DataContext as PagePropertiesViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Applied += OnApplied;
            }
        };
    }

    private void OnApplied(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

