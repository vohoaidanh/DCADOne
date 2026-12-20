// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>CR-52 b: the New symbol dialog; every decision is in <see cref="NewSymbolViewModel"/>.</summary>
public sealed partial class NewSymbolDialog : Window
{
    private NewSymbolViewModel? _viewModel;

    public NewSymbolDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Closed -= OnDone;
            }

            _viewModel = DataContext as NewSymbolViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Closed += OnDone;
            }
        };
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        SearchBox.Focus();
    }

    private void OnDone(object? sender, EventArgs e) => Close();

    private async void OnChooseFile(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } viewModel && await SvgFile.PickAsync(this, viewModel.FileFailed).ConfigureAwait(true) is { } file)
        {
            viewModel.UseFile(file.Name, file.Bytes);
        }
    }
}
