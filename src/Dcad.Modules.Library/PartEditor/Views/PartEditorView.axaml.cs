// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.Canvas.Avalonia;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>
/// The part editor's view (PE-03): layout only. Enter commits a text field (as focus loss does), a click on a check
/// opens its field, and the view model is disposed with the tab (the shell disposes the content when the tab closes).
/// </summary>
public sealed partial class PartEditorView : UserControl, IDisposable
{
    private PartEditorViewModel? _viewModel;

    public PartEditorView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
        ChecksList.SelectionChanged += OnCheckChosen;
        Canvas.CadPointerPressed += OnCanvasPressed;
        PinsList.KeyDown += OnPinsKeyDown;
        Canvas.CadPointerMoved += (_, e) =>
        {
            PointerText.Text = string.Create(CultureInfo.InvariantCulture, $"X {e.WorldPoint.X:0.##}  Y {e.WorldPoint.Y:0.##}");
            _viewModel?.PointerMoved(e.WorldPoint, Modifiers(e.KeyModifiers), 6 / Math.Max(Canvas.Viewport.Zoom, 0.01));
        };
        Canvas.CadPointerReleased += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                _viewModel?.PointerReleased(e.WorldPoint, Modifiers(e.KeyModifiers));
            }
        };
        Canvas.CadCancelRequested += (_, _) => _viewModel?.Cancel();

        // D-98: a pin row dragged from the grid lands on the drawing as that pin's connection point.
        DragDrop.SetAllowDrop(Canvas, true);
        Canvas.AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = _viewModel is { CanDraw: true } && PinDrag.Read(e.DataTransfer.TryGetText()) is not null ? DragDropEffects.Copy : DragDropEffects.None);
        Canvas.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (_viewModel is { } vm && PinDrag.Read(e.DataTransfer.TryGetText()) is { } pin)
            {
                var at = e.GetPosition(Canvas);
                vm.PlacePartPinAt(pin, Canvas.Viewport.ScreenToWorld(new Dcad.Core.Point2(at.X, at.Y)));
            }
        });

        // CE-10: every letter is the editor's while its canvas has the focus (the window asks the canvas first), so a
        // page's one-key command never runs here.
        Canvas.ToolKey = key => _viewModel is { } vm
            && ((DrawingCanvasBinding.TypedChar(key, Canvas.ToolKeyModifiers) is { } typed && vm.TypeChar(typed))
                || (KeyName(key) is { } name && vm.KeyPressed(name, ToolModifiers.None)));
        Canvas.ViewportSized += (_, _) => Fit();
        Canvas.PropertyChanged += (_, e) =>
        {
            if (e.Property == CadCanvasControl.ViewportProperty && _viewModel is not null)
            {
                _viewModel.Interaction.Viewport = Canvas.Viewport;
                ZoomText.Text = string.Create(CultureInfo.InvariantCulture, $"{100 * Canvas.Viewport.Zoom / Dcad.Canvas.Viewport.FullSizeZoom:0}%");
            }
        };
    }

    public void Dispose()
    {
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested -= OnFocusRequested;
            _viewModel.FitRequested -= OnFitRequested;
            _viewModel.ChecksRequested -= OnChecksRequested;
            _viewModel.TableRequested -= OnTableRequested;
            _viewModel.ImportSvgRequested -= OnImportSvgRequested;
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
            _viewModel.FitRequested -= OnFitRequested;
            _viewModel.ChecksRequested -= OnChecksRequested;
            _viewModel.TableRequested -= OnTableRequested;
        }

        _viewModel = DataContext as PartEditorViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested += OnFocusRequested;
            _viewModel.FitRequested += OnFitRequested;
            _viewModel.ChecksRequested += OnChecksRequested;
            _viewModel.TableRequested += OnTableRequested;
            _viewModel.ImportSvgRequested += OnImportSvgRequested;
            Fit();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.D9 && e.KeyModifiers == KeyModifiers.Control)
        {
            Fit();
            e.Handled = true;
            return;
        }

        if (e.Source is CadCanvasControl && _viewModel is { } vm)
        {
            var name = e.Key == Key.A && e.KeyModifiers == KeyModifiers.Control ? "CtrlA"
                : e.KeyModifiers is KeyModifiers.Alt or KeyModifiers.Shift ? KeyName(e.Key) : null;
            if (name is not null && vm.KeyPressed(name, Modifiers(e.KeyModifiers)))
            {
                e.Handled = true;
                return;
            }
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

    private void OnFitRequested(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Fit);

    /// <summary>D-92: the header's status shows the Checks table.</summary>
    private void OnChecksRequested(object? sender, EventArgs e) => BottomTabs.SelectedIndex = 2;

    private PointerPressedEventArgs? _gripPress;
    private Point _gripFrom;

    private void OnPinGripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _gripPress = e;
            _gripFrom = e.GetPosition(this);
        }
    }

    private void OnPinGripReleased(object? sender, PointerReleasedEventArgs e) => _gripPress = null;

    /// <summary>D-98: past a few pixels the grip starts a drag of its pin row.</summary>
    private void OnPinGripMoved(object? sender, PointerEventArgs e)
    {
        if (_gripPress is not { } press || sender is not Control { DataContext: PinRow row })
        {
            return;
        }

        var now = e.GetPosition(this);
        if (Math.Abs(now.X - _gripFrom.X) + Math.Abs(now.Y - _gripFrom.Y) >= 4)
        {
            _gripPress = null;
            _ = DragPinAsync(press, row);
        }
    }

    /// <summary>Never throws: nothing awaits it, and an exception out of a drag would end the application.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "A failed drag is shown, not worth failing the application for.")]
    private async Task DragPinAsync(PointerPressedEventArgs press, PinRow row)
    {
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(PinDrag.Text(row.Ref)));
            await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Copy);
        }
        catch (Exception ex)
        {
            _viewModel?.ShowError(ex.Message);
        }
    }

    /// <summary>D-93: the navigation rows under the cards open a table below the canvas.</summary>
    private void OnTableRequested(object? sender, int index) => BottomTabs.SelectedIndex = index;

    private void OnImportSvgRequested(object? sender, EventArgs e) => _ = PickSvgAsync();

    /// <summary>SD-10: one .svg chosen, read up to the limit (a larger file is refused by the import with its reason).</summary>
    private async Task PickSvgAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage || _viewModel is not { } viewModel)
        {
            return;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("SVG") { Patterns = ["*.svg"] }],
            }).ConfigureAwait(true);
            if (files.Count == 0)
            {
                return;
            }

            await using var stream = await files[0].OpenReadAsync().ConfigureAwait(true);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk).ConfigureAwait(true)) > 0 && buffer.Length <= SvgImport.MaxBytes)
            {
                buffer.Write(chunk, 0, read);
            }

            viewModel.ImportSvg(buffer.ToArray());
        }
        catch (IOException ex)
        {
            viewModel.ShowError(ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            viewModel.ShowError(ex.Message);
        }
    }

    /// <summary>CE-03: the drawing fitted with a margin (Ctrl+9, a function shown, the canvas sized).</summary>
    private void Fit()
    {
        if (_viewModel is null || Canvas.Viewport.ScreenWidth <= 0 || Canvas.Viewport.ScreenHeight <= 0)
        {
            return;
        }

        Canvas.Viewport = Canvas.Viewport.FitToRect(ComponentScene.Extent(_viewModel.Scene));
    }

    private void OnCanvasPressed(object? sender, CadPointerEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (e.ChangedButton == MouseButton.Left)
        {
            // About 6 screen pixels around the pointer.
            _viewModel.PointerPressed(e.WorldPoint, Modifiers(e.KeyModifiers), e.ClickCount, 6 / Math.Max(Canvas.Viewport.Zoom, 0.01));
        }
        else if (e.ChangedButton == MouseButton.Right)
        {
            _viewModel.Cancel(); // CE-11: right click ends what is in progress
        }
    }

    private static ToolModifiers Modifiers(KeyModifiers keys) =>
        (keys.HasFlag(KeyModifiers.Shift) ? ToolModifiers.Shift : ToolModifiers.None)
        | (keys.HasFlag(KeyModifiers.Alt) ? ToolModifiers.Alt : ToolModifiers.None)
        | (keys.HasFlag(KeyModifiers.Control) ? ToolModifiers.Ctrl : ToolModifiers.None);

    /// <summary>The key names <see cref="PartEditorViewModel.KeyPressed"/> takes.</summary>
    private static string? KeyName(Key key) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString(),
        Key.Enter => "Enter",
        Key.Space => "Space",
        Key.Back => "Back",
        Key.Delete => "Delete",
        Key.Left or Key.Right or Key.Up or Key.Down => key.ToString(),
        _ => null,
    };

    private void OnDuplicate(object? sender, RoutedEventArgs e) => _ = _viewModel?.SaveAsAsync();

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
