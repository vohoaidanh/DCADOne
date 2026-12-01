// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.PlotFrames.Creation;

/// <summary>CR-36 b: the New plot frame dialog; every decision is in <see cref="NewPlotFrameViewModel"/>.</summary>
public sealed partial class NewPlotFrameDialog : Window
{
    private NewPlotFrameViewModel? _viewModel;

    public NewPlotFrameDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Closed -= OnClosed;
            }

            _viewModel = DataContext as NewPlotFrameViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Closed += OnClosed;
            }
        };
    }

    private void OnClosed(object? sender, EventArgs e) => Close();
}
