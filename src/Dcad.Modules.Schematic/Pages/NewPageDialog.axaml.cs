// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.Core;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Dialog for creating new pages (PG-01, SR-PAGE-01).</summary>
public sealed partial class NewPageDialog : Window
{
    private NewPageViewModel? _viewModel;

    public NewPageDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.PageCreated -= OnPageCreated;
            }

            _viewModel = DataContext as NewPageViewModel;
            if (_viewModel is not null)
            {
                _viewModel.PageCreated += OnPageCreated;
            }
        };
    }

    private void OnPageCreated(SheetId sheetId, bool closeDialog)
    {
        if (closeDialog)
        {
            Close();
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
