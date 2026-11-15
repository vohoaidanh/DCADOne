// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Dcad.App.Localization;

namespace Dcad.App.Output;

/// <summary>Export tables (RP-05): the file or folder picker, opening what was written, closing. The work is the view
/// model's.</summary>
public sealed partial class ExportTablesDialog : Window
{
    private ExportTablesViewModel? _viewModel;

    public ExportTablesDialog() => InitializeComponent();

    /// <summary>A format a plugin would add but is not installed is shown dimmed.</summary>
    public static IValueConverter AvailableOpacity { get; } = new FuncValueConverter<bool, double>(available => available ? 1.0 : 0.45);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Detach();
        _viewModel = DataContext as ExportTablesViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Exported += OnExported;
            _viewModel.Closed += OnClosedByViewModel;
        }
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
        if (_viewModel is not { } viewModel)
        {
            return;
        }

        try
        {
            var current = viewModel.Target.Trim();
            var folder = viewModel.IsCsv ? current : Path.GetDirectoryName(current);
            var start = string.IsNullOrEmpty(folder) || !Directory.Exists(folder) ? null : await StorageProvider.TryGetFolderFromPathAsync(folder).ConfigureAwait(true);
            if (viewModel.IsCsv)
            {
                if (!StorageProvider.CanPickFolder)
                {
                    return;
                }

                var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { SuggestedStartLocation = start }).ConfigureAwait(true);
                if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
                {
                    viewModel.Target = path;
                }

                return;
            }

            if (!StorageProvider.CanSave)
            {
                return;
            }

            var extension = viewModel.Format.Renderer?.Extension ?? ".xlsx";
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = Path.GetFileName(current),
                SuggestedStartLocation = start,
                DefaultExtension = extension.TrimStart('.'),
                FileTypeChoices = [new FilePickerFileType(viewModel.Format.Name) { Patterns = ["*" + extension] }],
            }).ConfigureAwait(true);
            if (file?.TryGetLocalPath() is { } chosen)
            {
                viewModel.Target = chosen;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            viewModel.Error = ex.Message;
        }
    }

    private async void OnExported(object? sender, string path)
    {
        if (_viewModel is { OpenWhenDone: true } viewModel && Launcher is { } launcher)
        {
            try
            {
                _ = viewModel.IsCsv
                    ? await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path)).ConfigureAwait(true)
                    : await launcher.LaunchFileInfoAsync(new FileInfo(path)).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                viewModel.Error = Strings.Format(Strings.TablesOpenFailed, ex.Message);
                return;
            }
        }

        Close();
    }

    private void OnClosedByViewModel(object? sender, EventArgs e) => Close();
}
