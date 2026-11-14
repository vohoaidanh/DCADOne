// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>The New part dialog (PE-01): closes once its view model created the part, or on Cancel.</summary>
public sealed partial class NewPartDialog : Window
{
    private NewPartViewModel? _viewModel;

    public NewPartDialog() => InitializeComponent();

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        MakerBox.Focus();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Created -= OnCreated;
        }

        _viewModel = DataContext as NewPartViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Created += OnCreated;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Created -= OnCreated;
        }
    }

    private void OnCreated(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
