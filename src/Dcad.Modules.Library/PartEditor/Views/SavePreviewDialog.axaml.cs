// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>The Save preview dialog (K-06): closes on Save or Cancel; the view model holds the answer.</summary>
public sealed partial class SavePreviewDialog : Window
{
    private SavePreviewViewModel? _viewModel;

    public SavePreviewDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = DataContext as SavePreviewViewModel;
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
