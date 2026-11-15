// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>The symbol selection of the component editor (DL-09): closes on Choose or Cancel; a double-click chooses.</summary>
public sealed partial class SymbolPickerDialog : Window
{
    private SymbolPickerViewModel? _viewModel;

    public SymbolPickerDialog() => InitializeComponent();

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        SearchBox.Focus();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = DataContext as SymbolPickerViewModel;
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

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel?.ChooseCommand.CanExecute(null) == true)
        {
            _viewModel.ChooseCommand.Execute(null);
        }
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
