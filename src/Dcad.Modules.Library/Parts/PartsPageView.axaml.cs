// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Dcad.Modules.Library.Parts;

/// <summary>
/// P9: the Parts page. Thin: it builds the grid's columns from the view model's (a cell binds <c>Cells[i].Text</c>), tells
/// it the selected rows, and does what needs the window - the clipboard (Ctrl+V pastes a block of cells, Ctrl+D fills down)
/// and the file pickers of Import and Export.
/// </summary>
public sealed partial class PartsPageView : UserControl, IDisposable
{
    private PartsPageViewModel? _viewModel;

    public PartsPageView()
    {
        InitializeComponent();
        Grid.SelectionChanged += (_, _) =>
        {
            if (_viewModel is { } viewModel)
            {
                viewModel.SelectedRows = [.. Grid.SelectedItems.OfType<PartRowViewModel>()];
            }
        };
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is { } old)
        {
            old.ColumnsChanged -= OnColumnsChanged;
        }

        _viewModel = DataContext as PartsPageViewModel;
        if (_viewModel is { } viewModel)
        {
            viewModel.ColumnsChanged += OnColumnsChanged;
        }

        BuildColumns();
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private void OnColumnsChanged(object? sender, EventArgs e) => BuildColumns();

    private void BuildColumns()
    {
        Grid.Columns.Clear();
        ReplaceColumns.Items.Clear();
        if (_viewModel is not { } viewModel)
        {
            return;
        }

        for (var i = 0; i < viewModel.Columns.Count; i++)
        {
            var column = viewModel.Columns[i];
            Grid.Columns.Add(new DataGridTextColumn
            {
                Header = column.Header,
                Binding = new Binding($"{nameof(PartRowViewModel.Cells)}[{i.ToString(CultureInfo.InvariantCulture)}].{nameof(PartCellViewModel.Text)}") { Mode = BindingMode.TwoWay },
                IsReadOnly = column.IsReadOnly,
                Width = column.IsField ? new DataGridLength(110) : DataGridLength.Auto,
            });
            ReplaceColumns.Items.Add(column.Header);
        }

        ReplaceColumns.SelectedIndex = Math.Min(viewModel.ReplaceColumn, viewModel.Columns.Count - 1);
    }

    private int CurrentColumn => Grid.CurrentColumn is { } column ? Grid.Columns.IndexOf(column) : -1;

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is not { } viewModel || e.KeyModifiers != KeyModifiers.Control || !Grid.IsKeyboardFocusWithin)
        {
            return;
        }

        if (e.Key == Key.D)
        {
            e.Handled = true;
            viewModel.FillDown(CurrentColumn);
            return;
        }

        if (e.Key != Key.V || Grid.SelectedItem is not PartRowViewModel row)
        {
            return;
        }

        e.Handled = true;
        string? text;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            text = clipboard is null ? null : await clipboard.TryGetTextAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException or TimeoutException)
        {
            viewModel.Show(ex.Message, error: true);
            return;
        }

        if (!string.IsNullOrEmpty(text))
        {
            viewModel.Paste(text, viewModel.Rows.IndexOf(row), Math.Max(0, CurrentColumn));
        }
    }

    private void OnFillDown(object? sender, RoutedEventArgs e) => _viewModel?.FillDown(Math.Max(0, CurrentColumn));

    private async void OnImport(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } viewModel || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("CSV") { Patterns = ["*.csv", "*.txt"] }],
            }).ConfigureAwait(true);
            if (files.Count == 0)
            {
                return;
            }

            await using var stream = await files[0].OpenReadAsync().ConfigureAwait(true);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            viewModel.PreviewImport(await reader.ReadToEndAsync().ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            viewModel.Show(ex.Message, error: true);
        }
    }

    private async void OnExport(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } viewModel || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } storage)
        {
            return;
        }

        var formats = viewModel.Formats;
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = LibraryStrings.PartsTitle.ToLowerInvariant(),
                DefaultExtension = formats[0].Extension.TrimStart('.'),
                FileTypeChoices = [.. formats.Select(f => new FilePickerFileType(f.Name(culture)) { Patterns = ["*" + f.Extension] })],
            }).ConfigureAwait(true);
            if (file is null)
            {
                return;
            }

            var renderer = formats.FirstOrDefault(f => file.Name.EndsWith(f.Extension, StringComparison.OrdinalIgnoreCase)) ?? formats[0];
            await using var stream = await file.OpenWriteAsync().ConfigureAwait(true);
            viewModel.Export(stream, renderer, file.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            viewModel.Show(ex.Message, error: true);
        }
    }
}
