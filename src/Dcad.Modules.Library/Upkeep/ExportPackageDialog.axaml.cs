// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>Export package (LB-32): Save… asks where the .dcadlib goes and lets the view model write it.</summary>
public sealed partial class ExportPackageDialog : Window
{
    private ExportPackageViewModel? _viewModel;

    public ExportPackageDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnClosedByViewModel;
        }

        _viewModel = DataContext as ExportPackageViewModel;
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

    private async void OnSave(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } viewModel || !StorageProvider.CanSave)
        {
            return;
        }

        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = viewModel.SuggestedFileName,
                DefaultExtension = "dcadlib",
                FileTypeChoices = [new FilePickerFileType("dcad library") { Patterns = ["*.dcadlib"] }],
            }).ConfigureAwait(true);
            if (file is null)
            {
                return;
            }

            await using var stream = await file.OpenWriteAsync().ConfigureAwait(true);
            viewModel.Export(stream, file.Name);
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
