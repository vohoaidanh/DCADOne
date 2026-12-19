// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>Promote to library (LB-31): closes when its view model is done or was cancelled.</summary>
public sealed partial class PromoteDialog : Window
{
    private PromoteViewModel? _viewModel;

    public PromoteDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Follow(DataContext as PromoteViewModel);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Follow(null);
    }

    private void Follow(PromoteViewModel? viewModel)
    {
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.Closed += OnClosedByViewModel;
        }
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
