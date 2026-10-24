// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Dcad.App.ViewModels;
using Dcad.Canvas.Avalonia;

namespace Dcad.App.Views;

public sealed partial class MainWindow : Window
{
    /// <summary>Gap between the cursor and the command input box (SH-14: "next to the cursor, never over the snap marker").</summary>
    private const double CommandBoxOffset = 18;

    private bool _confirmedClose;
    private CadCanvasControl? _lastCanvas;
    private CommandPaletteViewModel? _palette;
    private Point _pointer;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        Opened += OnOpened;

        // SH-14 / SH-17: letters typed on a canvas go to the command input; Enter on a canvas repeats the last
        // command; Esc also cancels a running command. Tunnel handlers see the keys before the canvas does.
        AddHandler(TextInputEvent, OnWindowTextInput, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        DocumentArea.AddHandler(PointerMovedEvent, OnDocumentPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);

        // The canvas Esc / a closed palette return the focus to: the last one that had it, however it got it.
        AddHandler(GotFocusEvent, (_, e) =>
        {
            if (e.Source is CadCanvasControl canvas)
            {
                _lastCanvas = canvas;
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        // The box's size is only known once it shows (and changes with the prompt): keep it inside the area.
        CommandBox.SizeChanged += (_, _) => PlaceCommandBox();
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_palette is not null)
        {
            _palette.PropertyChanged -= OnPaletteChanged;
        }

        _palette = ViewModel?.Palette;
        if (_palette is not null)
        {
            _palette.PropertyChanged += OnPaletteChanged;
        }
    }

    /// <summary>The canvas that has the keyboard focus, or null (a text box, grid or dialog has it).</summary>
    private CadCanvasControl? FocusedCanvas() => FocusManager?.GetFocusedElement() as CadCanvasControl;

    private void OnWindowTextInput(object? sender, TextInputEventArgs e)
    {
        if (ViewModel is not { } vm || vm.CommandInput.IsOpen || FocusedCanvas() is null
            || string.IsNullOrEmpty(e.Text) || !StartsCommandText(e.Text[0]))
        {
            return;
        }

        vm.CommandInput.Open(e.Text);
        e.Handled = true;
        CommandBoxInput.Focus();
        CommandBoxInput.CaretIndex = CommandBoxInput.Text?.Length ?? 0;
    }

    /// <summary>Letters, digits and the coordinate characters (@ for relative, &lt; for polar, signs) open the input.</summary>
    private static bool StartsCommandText(char c) => char.IsLetterOrDigit(c) || c is '@' or '-' or '.' or ',' or '<';

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm || e.KeyModifiers != KeyModifiers.None || FocusedCanvas() is null)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                vm.CommandInput.Submit(); // empty: repeat the last command, or accept the running command's default
                e.Handled = true;
                break;
            case Key.Escape:
                vm.CommandInput.Escape(); // not handled: the canvas cancels its tool too
                break;
        }
    }

    private void OnCommandBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                vm.CommandInput.Submit();
                FocusCanvas();
                e.Handled = true;
                break;
            case Key.Escape:
                vm.CommandInput.Escape();
                FocusCanvas();
                e.Handled = true;
                break;
            case Key.Tab:
                vm.CommandInput.Complete();
                CommandBoxInput.CaretIndex = CommandBoxInput.Text?.Length ?? 0;
                e.Handled = true;
                break;
            case Key.Up:
                vm.CommandInput.Move(-1);
                e.Handled = true;
                break;
            case Key.Down:
                vm.CommandInput.Move(+1);
                e.Handled = true;
                break;
        }
    }

    /// <summary>Clicking elsewhere drops the half-typed text (the running command, if any, keeps going).</summary>
    private void OnCommandBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.CommandInput is { IsOpen: true } input)
        {
            input.Close();
        }
    }

    private void FocusCanvas()
    {
        if (_lastCanvas is { } canvas && TopLevel.GetTopLevel(canvas) is not null)
        {
            canvas.Focus();
        }
    }

    /// <summary>The input box and the prompt follow the cursor at an offset, kept inside the document area.</summary>
    private void OnDocumentPointerMoved(object? sender, PointerEventArgs e)
    {
        _pointer = e.GetPosition(DocumentArea);
        PlaceCommandBox();
    }

    private void PlaceCommandBox()
    {
        var area = DocumentArea.Bounds;
        var size = CommandBox.Bounds.Size;
        Avalonia.Controls.Canvas.SetLeft(CommandBox, Math.Clamp(_pointer.X + CommandBoxOffset, 0, Math.Max(0, area.Width - size.Width)));
        Avalonia.Controls.Canvas.SetTop(CommandBox, Math.Clamp(_pointer.Y + CommandBoxOffset, 0, Math.Max(0, area.Height - size.Height)));
    }

    private void OnSearchBoxPressed(object? sender, PointerPressedEventArgs e)
    {
        ViewModel?.Palette.OpenCommand.Execute(null);
        e.Handled = true;
    }

    private void OnPaletteChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CommandPaletteViewModel.IsOpen) || _palette is null)
        {
            return;
        }

        if (_palette.IsOpen)
        {
            Dispatcher.UIThread.Post(() => PaletteInput.Focus());
        }
        else
        {
            FocusCanvas(); // however it closed (Enter, a click, Esc, the backdrop), before the entry runs a dialog
        }
    }

    private void OnPaletteKeyDown(object? sender, KeyEventArgs e)
    {
        if (_palette is null)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Up:
                _palette.Move(-1);
                e.Handled = true;
                break;
            case Key.Down:
                _palette.Move(+1);
                e.Handled = true;
                break;
            case Key.Enter:
                _palette.RunSelectedCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape:
                _palette.CloseCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnPaletteBackdropPressed(object? sender, PointerPressedEventArgs e) => _palette?.CloseCommand.Execute(null);

    /// <summary>Clicks inside the palette must not reach the backdrop (which closes it).</summary>
    private void OnPaletteBoxPressed(object? sender, PointerPressedEventArgs e) => e.Handled = true;

    /// <summary>Crash recovery (M5-T12): once the window is up, offer any autosave a previous session left behind.</summary>
    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        // async void: nothing may escape. Recovery reads files that may be locked or gone; it reports, never throws.
        try
        {
            await viewModel.Session.RecoverAfterCrashAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            viewModel.Session.LastError = ex.Message;
        }
    }

    private void OnExit(object? sender, RoutedEventArgs e) => Close();

    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    /// <summary>Edit > Settings: one tab per registered settings page (M5-T13).</summary>
    private async void OnSettings(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            await new SettingsDialog(viewModel.CreateSettingsPages()).ShowDialog(this);
        }
    }

    /// <summary>
    /// Cancels the close, resolves unsaved changes asynchronously, then closes for real if the user
    /// didn't cancel (Window.Closing has no async form, so this is the usual two-step pattern).
    /// </summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_confirmedClose || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        e.Cancel = true;
        if (await viewModel.Session.ResolveUnsavedChangesAsync())
        {
            _confirmedClose = true;
            Close();
        }
    }
}
