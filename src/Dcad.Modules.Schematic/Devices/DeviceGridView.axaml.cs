// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// Device manager grid (M5-T5). Clipboard paste is handled here rather than through ProDataGrid's
/// own clipboard pipeline (ADR 0008: keep the adapter thin and testable) - Ctrl+V reads the clipboard
/// as plain TSV text and hands it to <see cref="DeviceGridViewModel.PasteRows"/>, which is what turns
/// it into undoable commands.
/// </summary>
public sealed partial class DeviceGridView : UserControl, IDisposable
{
    private DeviceGridViewModel? _viewModel;
    private DataGridCollectionView? _rows;
    private bool _mirroring;

    public DeviceGridView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);

        // CR-06: Del deletes the selected devices. Seen on the way down: the DataGrid marks Del handled itself, so a
        // bubbling handler never gets it. A cell being edited (its TextBox has the focus) keeps Del for its text.
        AddHandler(KeyDownEvent, OnDeleteKey, RoutingStrategies.Tunnel);

        // Row selection <-> the shared selection (M5-T9); the view model decides, this only moves rows.
        Grid.SelectionChanged += (_, _) =>
        {
            if (!_mirroring)
            {
                _viewModel?.SelectRows(Grid.SelectedItems.OfType<DeviceRowViewModel>());
            }
        };
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.SelectionMirrored -= OnSelectionMirrored;
                _viewModel.PropertyChanged -= OnViewModelChanged;
            }

            _viewModel = DataContext as DeviceGridViewModel;
            if (_viewModel is not null)
            {
                // CR-25: the rows through a view - filtered by the box, grouped by location on request.
                var model = _viewModel;
                _rows = new DataGridCollectionView(model.Rows) { Filter = row => row is DeviceRowViewModel r && model.Matches(r) };
                Grid.ItemsSource = _rows;
                _viewModel.SelectionMirrored += OnSelectionMirrored;
                _viewModel.PropertyChanged += OnViewModelChanged;
                OnSelectionMirrored(_viewModel, EventArgs.Empty);
            }
        };
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_rows is null || _viewModel is null)
        {
            return;
        }

        if (e.PropertyName == nameof(DeviceGridViewModel.FilterText))
        {
            _rows.Refresh();
        }
        else if (e.PropertyName == nameof(DeviceGridViewModel.GroupByLocation))
        {
            _rows.GroupDescriptions.Clear();
            if (_viewModel.GroupByLocation)
            {
                _rows.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(DeviceRowViewModel.Location)));
            }
        }
    }

    /// <summary>CR-25: the column chooser - a check box per named column.</summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (ColumnChoices.Children.Count > 0)
        {
            return;
        }

        foreach (var column in Grid.Columns.Where(c => c.Header is string { Length: > 0 }))
        {
            var choice = new CheckBox { Content = column.Header, IsChecked = column.IsVisible };
            choice.IsCheckedChanged += (_, _) => column.IsVisible = choice.IsChecked == true;
            ColumnChoices.Children.Add(choice);
        }
    }

    /// <summary>Called by the host when the tab closes: releases the view model's subscriptions.</summary>
    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private void OnSelectionMirrored(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _mirroring = true;
        try
        {
            Grid.SelectedItems.Clear();
            foreach (var row in _viewModel.SelectedRows)
            {
                Grid.SelectedItems.Add(row);
            }

            if (_viewModel.SelectedRows.Count > 0)
            {
                Grid.ScrollIntoView(_viewModel.SelectedRows[0], null);
            }
        }
        finally
        {
            _mirroring = false;
        }
    }

    private void OnDeleteKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift && e.Source is not TextBox && DataContext is DeviceGridViewModel viewModel)
        {
            e.Handled = true; // not the page's DELETE behind the table
            viewModel.DeleteSelected();
        }
    }

    private void OnExport(object? sender, RoutedEventArgs e) => (DataContext as DeviceGridViewModel)?.Export();

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control)
        {
            return;
        }

        if (DataContext is not DeviceGridViewModel viewModel)
        {
            return;
        }

        e.Handled = true;
        var startRow = Math.Max(0, Grid.SelectedIndex);
        string? text;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            text = clipboard is null ? null : await clipboard.TryGetTextAsync();
        }
        // async void: anything escaping here would take the app down. The OS clipboard can be locked
        // by another process (COMException on Windows) or time out (X11), so report it instead.
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException or TimeoutException)
        {
            viewModel.LastError = $"Cannot read the clipboard: {ex.Message}";
            return;
        }

        if (!string.IsNullOrEmpty(text))
        {
            viewModel.PasteRows(startRow, text);
        }
    }
}
