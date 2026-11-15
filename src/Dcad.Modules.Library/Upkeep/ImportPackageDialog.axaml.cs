// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>Import package (LB-33): Choose… reads the .dcadlib into the view model, which checks it before anything is written.</summary>
public sealed partial class ImportPackageDialog : Window
{
    private ImportPackageViewModel? _viewModel;

    public ImportPackageDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = DataContext as ImportPackageViewModel;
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

    private async void OnChoose(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } viewModel || !StorageProvider.CanOpen)
        {
            return;
        }

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("dcad library") { Patterns = ["*.dcadlib"] }],
            }).ConfigureAwait(true);
            if (files.Count == 0)
            {
                return;
            }

            await using var stream = await files[0].OpenReadAsync().ConfigureAwait(true);
            viewModel.Load(stream);
        }
        catch (IOException ex)
        {
            viewModel.Error = ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            viewModel.Error = ex.Message;
        }
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
