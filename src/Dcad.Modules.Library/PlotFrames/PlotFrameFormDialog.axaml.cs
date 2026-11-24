// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>The New / Edit plot frame form: layout only; it closes when the view model says so and lets it go.</summary>
public sealed partial class PlotFrameFormDialog : Window
{
    private PlotFrameFormViewModel? _viewModel;

    public PlotFrameFormDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = DataContext as PlotFrameFormViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Closed += OnClosedByViewModel;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
            _viewModel.Dispose();
        }
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
