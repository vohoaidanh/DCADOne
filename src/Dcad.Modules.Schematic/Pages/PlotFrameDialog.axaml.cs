// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>CR-36 a: the *Plot frame* dialog; every decision is in <see cref="PlotFrameDialogViewModel"/>.</summary>
public sealed partial class PlotFrameDialog : Window
{
    private PlotFrameDialogViewModel? _viewModel;

    public PlotFrameDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Applied -= OnApplied;
            }

            _viewModel = DataContext as PlotFrameDialogViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Applied += OnApplied;
            }
        };
    }

    private void OnApplied(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
