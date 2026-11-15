// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Dcad.App.Localization;

namespace Dcad.App.Output;

/// <summary>Export PDF / Print (RP-01, RP-02): the file picker, opening the written file in the system viewer, closing.
/// The work is the view model's.</summary>
public sealed partial class ExportPdfDialog : Window
{
    private ExportPdfViewModel? _viewModel;

    public ExportPdfDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Detach();
        _viewModel = DataContext as ExportPdfViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Exported += OnExported;
            _viewModel.Closed += OnClosedByViewModel;
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // Closed while exporting (the title bar's X): stop the export; nothing partial is left.
        if (_viewModel is { IsBusy: true })
        {
            _viewModel.CancelCommand.Execute(null);
        }

        base.OnClosing(e);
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
            _viewModel.Exported -= OnExported;
            _viewModel.Closed -= OnClosedByViewModel;
        }
    }

    private async void OnBrowse(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } viewModel || !StorageProvider.CanSave)
        {
            return;
        }

        try
        {
            var folder = Path.GetDirectoryName(viewModel.FilePath);
            var start = string.IsNullOrEmpty(folder) || !Directory.Exists(folder) ? null : await StorageProvider.TryGetFolderFromPathAsync(folder).ConfigureAwait(true);
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = Path.GetFileName(viewModel.FilePath),
                SuggestedStartLocation = start,
                DefaultExtension = "pdf",
                FileTypeChoices = [FilePickerFileTypes.Pdf],
            }).ConfigureAwait(true);
            if (file?.TryGetLocalPath() is { } path)
            {
                viewModel.FilePath = path;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            viewModel.Error = ex.Message;
        }
    }

    private async void OnExported(object? sender, string path)
    {
        if (_viewModel is { } viewModel && (viewModel.IsPrint || viewModel.OpenWhenDone) && Launcher is { } launcher)
        {
            try
            {
                await launcher.LaunchFileInfoAsync(new FileInfo(path)).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                viewModel.Error = Strings.Format(Strings.PdfOpenFailed, ex.Message);
                return;
            }
        }

        Close();
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
