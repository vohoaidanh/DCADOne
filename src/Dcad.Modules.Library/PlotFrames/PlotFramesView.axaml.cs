// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>The page of templates: layout only. Import and Export pick the file here; a double click on a card is Edit. The view
/// model goes when the tab closes.</summary>
public sealed partial class PlotFramesView : UserControl, IDisposable
{
    public PlotFramesView()
    {
        InitializeComponent();
        CardList.DoubleTapped += (_, _) =>
        {
            if (DataContext is PlotFramesViewModel { DesignCommand: { } edit } && edit.CanExecute(null))
            {
                edit.Execute(null);
            }
        };
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private async void OnImport(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PlotFramesViewModel viewModel || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("dcad plot frame") { Patterns = ["*.json"] }],
            }).ConfigureAwait(true);
            if (files.Count == 0)
            {
                return;
            }

            await using var stream = await files[0].OpenReadAsync().ConfigureAwait(true);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer).ConfigureAwait(true);
            viewModel.Import(buffer.ToArray());
        }
        catch (IOException ex)
        {
            viewModel.Message = ex.Message;
            viewModel.MessageIsError = true;
        }
        catch (UnauthorizedAccessException ex)
        {
            viewModel.Message = ex.Message;
            viewModel.MessageIsError = true;
        }
    }

    private async void OnExport(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PlotFramesViewModel viewModel || viewModel.ExportBytes() is not { } bytes || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } storage)
        {
            return;
        }

        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = viewModel.ExportFileName,
                DefaultExtension = "json",
                FileTypeChoices = [new FilePickerFileType("dcad plot frame") { Patterns = ["*.json"] }],
            }).ConfigureAwait(true);
            if (file is null)
            {
                return;
            }

            await using var stream = await file.OpenWriteAsync().ConfigureAwait(true);
            await stream.WriteAsync(bytes).ConfigureAwait(true);
            viewModel.Exported(file.Name);
        }
        catch (IOException ex)
        {
            viewModel.Message = ex.Message;
            viewModel.MessageIsError = true;
        }
        catch (UnauthorizedAccessException ex)
        {
            viewModel.Message = ex.Message;
            viewModel.MessageIsError = true;
        }
    }
}
