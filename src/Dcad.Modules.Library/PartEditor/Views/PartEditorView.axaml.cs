// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.Core;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>
/// The part editor's view (PE-03): layout only. Enter commits a text field (as focus loss does), a click on a check
/// opens its field, and the view model is disposed with the tab (the shell disposes the content when the tab closes).
/// </summary>
public sealed partial class PartEditorView : UserControl, IDisposable
{
    private readonly EditorCanvas _canvas;
    private PartEditorViewModel? _viewModel;

    public PartEditorView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
        ChecksList.SelectionChanged += OnCheckChosen;
        PinsList.KeyDown += OnPinsKeyDown;
        _canvas = new EditorCanvas(Canvas, PointerText, ZoomText);
    }

    public void Dispose()
    {
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested -= OnFocusRequested;
            _viewModel.ChecksRequested -= OnChecksRequested;
            _viewModel.TableRequested -= OnTableRequested;
            _canvas.ViewModel = null;
            _viewModel.Dispose();
            _viewModel = null;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested -= OnFocusRequested;
            _viewModel.ChecksRequested -= OnChecksRequested;
            _viewModel.TableRequested -= OnTableRequested;
        }

        _viewModel = DataContext as PartEditorViewModel;
        _canvas.ViewModel = _viewModel;
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested += OnFocusRequested;
            _viewModel.ChecksRequested += OnChecksRequested;
            _viewModel.TableRequested += OnTableRequested;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_canvas.KeyDown(e))
        {
            e.Handled = true;
            return;
        }

        var textBox = e.Source as TextBox ?? (e.Source as Visual)?.FindAncestorOfType<TextBox>();
        if (e.Key == Key.Enter && textBox is { IsReadOnly: false })
        {
            BindingOperations.GetBindingExpressionBase(textBox, TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
    }

    private void OnCheckChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (ChecksList.SelectedItem is CheckRow row && _viewModel is not null)
        {
            _viewModel.GoToCheckCommand.Execute(row);
            ChecksList.SelectedItem = null;
        }
    }

    // After the selection showed its sections they are laid out; then the control tagged with the field's key takes focus.
    private void OnFocusRequested(object? sender, string field) =>
        Dispatcher.UIThread.Post(() => PropertiesPane.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => Equals(c.Tag, field) && c.IsVisible)?.Focus());

    /// <summary>D-92: the header's status shows the Checks table.</summary>
    private void OnChecksRequested(object? sender, EventArgs e) => BottomTabs.SelectedIndex = 2;

    /// <summary>D-93: the navigation rows under the cards open a table below the canvas.</summary>
    private void OnTableRequested(object? sender, int index) => BottomTabs.SelectedIndex = index;

    private void OnDuplicate(object? sender, RoutedEventArgs e) => BackgroundTask.Run(_viewModel?.SaveAsAsync());

    // §5: Ctrl+V pastes rows into the pin table, Del deletes the selected row.
    private async void OnPinsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None)
        {
            _viewModel?.DeletePinCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            await PasteFromClipboardAsync().ConfigureAwait(true);
        }
    }

    private async void OnPastePins(object? sender, RoutedEventArgs e) => await PasteFromClipboardAsync().ConfigureAwait(true);

    private async Task PasteFromClipboardAsync()
    {
        if (_viewModel is null || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        string? text;
        try
        {
            text = await clipboard.TryGetTextAsync().ConfigureAwait(true);
        }

        // async void callers: a locked or slow OS clipboard is said, never thrown (as the Devices table does).
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException or TimeoutException)
        {
            _viewModel.ShowError(ex.Message);
            return;
        }

        _viewModel.PastePins(text ?? string.Empty);
    }
}
