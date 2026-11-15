// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>Update from library (LB-30): closes when its view model updated or was cancelled.</summary>
public sealed partial class UpdateFromLibraryDialog : Window
{
    private UpdateFromLibraryViewModel? _viewModel;

    public UpdateFromLibraryDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = DataContext as UpdateFromLibraryViewModel;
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
        }
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
