// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.App.Output;

/// <summary>Release revision (CR-48). The work is the view model's.</summary>
public sealed partial class ReleaseDialog : Window
{
    private ReleaseViewModel? _viewModel;

    public ReleaseDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Detach();
        _viewModel = DataContext as ReleaseViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Closed += OnClosedByViewModel;
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        WhatChanged.Focus(); // the rest is filled in already
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Detach();
    }

    private void Detach()
    {
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
