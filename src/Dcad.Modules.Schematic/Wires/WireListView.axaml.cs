// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>The Wires table (RP-06). The keys of the table - Del deletes the selected wires (CR-06), Ctrl+Enter in an
/// edited cell fills that column of every selected row, Ctrl+V pastes tab-separated text from the focused cell - and the
/// From / To links; every change is the view model's. Disposed by the host when its tab closes, which releases its view
/// model's subscriptions.</summary>
public sealed partial class WireListView : UserControl, IDisposable
{
    /// <summary>The grid's columns, left to right.</summary>
    private static readonly WireColumn[] Columns =
        [WireColumn.Number, WireColumn.From, WireColumn.To, WireColumn.Csa, WireColumn.Color, WireColumn.Type, WireColumn.Signal, WireColumn.Locked];

    public WireListView()
    {
        InitializeComponent();
        // Seen on the way down: the DataGrid marks Del and Enter handled itself, so a bubbling handler never gets them.
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private WireColumn? CurrentColumn
    {
        get
        {
            var index = Grid.CurrentColumn is { } column ? Grid.Columns.IndexOf(column) : -1;
            return index >= 0 && index < Columns.Length ? Columns[index] : null;
        }
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not WireListViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Delete && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift && e.Source is not TextBox)
        {
            e.Handled = true; // not the page's DELETE behind the table
            viewModel.Delete([.. Grid.SelectedItems.OfType<WireRowViewModel>().Select(r => r.Id)]);
        }
        else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Control && e.Source is TextBox box && CurrentColumn is { } fill)
        {
            // RP-06 Fill: the text being typed goes to this column of every selected row, as one step.
            e.Handled = true;
            var text = box.Text ?? string.Empty;
            var rows = Grid.SelectedItems.OfType<WireRowViewModel>().Select(r => r.Id).ToList();
            Grid.CancelEdit();
            viewModel.Fill(fill, text, rows);
        }
        else if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control && e.Source is not TextBox)
        {
            e.Handled = true;
            var startRow = Math.Max(0, Grid.SelectedIndex);
            var startColumn = CurrentColumn ?? WireColumn.Number;
            string? text;
            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                text = clipboard is null ? null : await clipboard.TryGetTextAsync();
            }
            // async void: anything escaping here would take the app down; a locked clipboard is said instead.
            catch (Exception ex) when (ex is ExternalException or InvalidOperationException or TimeoutException)
            {
                viewModel.LastError = ex.Message;
                return;
            }

            if (!string.IsNullOrEmpty(text))
            {
                viewModel.Paste(startRow, startColumn, text);
            }
        }
    }

    private void OnExport(object? sender, RoutedEventArgs e) => (DataContext as WireListViewModel)?.Export();

    private void OnRevealFrom(object? sender, RoutedEventArgs e) => Reveal(sender, from: true);

    private void OnRevealTo(object? sender, RoutedEventArgs e) => Reveal(sender, from: false);

    private void Reveal(object? sender, bool from)
    {
        if ((sender as Control)?.DataContext is WireRowViewModel row && DataContext is WireListViewModel viewModel)
        {
            viewModel.RevealEnd(row, from);
        }
    }
}
