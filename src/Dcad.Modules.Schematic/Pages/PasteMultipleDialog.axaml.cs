// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>DP-G3: closes when the view model is done or on Cancel; the work is the view model's.</summary>
public sealed partial class PasteMultipleDialog : Window
{
    private PasteMultipleViewModel? _viewModel;

    public PasteMultipleDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Done -= OnDone;
            }

            _viewModel = DataContext as PasteMultipleViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Done += OnDone;
            }
        };
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Done -= OnDone;
        }
    }

    private void OnDone(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
