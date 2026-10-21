// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>
/// Device manager grid (M5-T5). Clipboard paste is handled here rather than through ProDataGrid's
/// own clipboard pipeline (ADR 0008: keep the adapter thin and testable) - Ctrl+V reads the clipboard
/// as plain TSV text and hands it to <see cref="DeviceGridViewModel.PasteRows"/>, which is what turns
/// it into undoable commands.
/// </summary>
public sealed partial class DeviceGridView : UserControl
{
    public DeviceGridView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
    }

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
