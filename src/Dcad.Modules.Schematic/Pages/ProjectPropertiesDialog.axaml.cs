// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Dialog for project properties (PR-02, SR-DEV-15).</summary>
public sealed partial class ProjectPropertiesDialog : Window
{
    private ProjectPropertiesViewModel? _viewModel;

    public ProjectPropertiesDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Applied -= OnApplied;
            }

            _viewModel = DataContext as ProjectPropertiesViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Applied += OnApplied;
            }
        };
    }

    private void OnApplied(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

