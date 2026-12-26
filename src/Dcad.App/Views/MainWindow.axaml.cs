// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Avalonia;
using Dcad.Core;

namespace Dcad.App.Views;

public sealed partial class MainWindow : Window
{
    /// <summary>Gap between the cursor and the command input box (SH-14: "next to the cursor, never over the snap marker").</summary>
    private const double CommandBoxOffset = 18;

    private bool _confirmedClose;
    private CadCanvasControl? _lastCanvas;
    private CommandPaletteViewModel? _palette;
    private BackstageViewModel? _backstage;
    private RibbonViewModel? _ribbon;
    private HelpSheetViewModel? _help;
    private CommandLineViewModel? _commandLine;
    private MainWindowViewModel? _shell;
    private WindowState _beforeFullScreen = WindowState.Normal;
    private bool _altAlone;
    private bool _swallowTextInput;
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
        AddHandler(KeyUpEvent, OnWindowKeyUp, RoutingStrategies.Tunnel);

        // Del runs DELETE only when nothing under the focus took it (CR-06): a text box edits its text, the Devices and
        // Wires tables delete their rows, a symbol in hand swallows it. A window KeyBinding would run before all of them.
        AddHandler(KeyDownEvent, OnWindowDeleteKey);
        AddHandler(KeyDownEvent, OnWindowEditKey); // SE-10, SE-12: after a text box or grid took its own Ctrl+C / V

        // Windows: releasing Alt alone starts the system menu loop (SC_KEYMENU), which swallows the next key, so
        // Alt, F would never reach the KeyTips. The window has no menu bar (D-04 ribbon), so that loop is dropped.
        if (OperatingSystem.IsWindows())
        {
            Win32Properties.AddWndProcHookCallback(this, SuppressKeyboardMenuLoop);
        }

        // Any click hides the KeyTips (SH-05), and an Alt+click is not "Alt alone".
        AddHandler(PointerPressedEvent, (_, _) =>
        {
            _altAlone = false;
            if (ViewModel?.Ribbon is { KeyTipLevel: not RibbonKeyTipLevel.None } ribbon)
            {
                ribbon.KeyTipLevel = RibbonKeyTipLevel.None;
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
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

        DocumentArea.AddHandler(PointerPressedEvent, OnDocumentAreaPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        DocumentArea.AddHandler(PointerReleasedEvent, OnDocumentAreaReleased, RoutingStrategies.Tunnel, handledEventsToo: true);

        // SH-08 / SH-09 / SH-18: the columns' widths, saved when a drag ends.
        LeftColumnResizer.DragDelta += (_, e) =>
        {
            if (ViewModel is { } vm)
            {
                vm.LeftColumnWidth = Math.Clamp(vm.LeftColumnWidth + e.Vector.X, AppSettings.MinLeftColumnWidth, AppSettings.MaxLeftColumnWidth);
            }
        };
        LeftColumnResizer.DragCompleted += (_, _) => ViewModel?.SaveLayout();
        RightColumnResizer.DragDelta += (_, e) =>
        {
            if (ViewModel is { } vm)
            {
                vm.RightColumnWidth = Math.Clamp(vm.RightColumnWidth - e.Vector.X, AppSettings.MinRightColumnWidth, AppSettings.MaxRightColumnWidth);
            }
        };
        RightColumnResizer.DragCompleted += (_, _) => ViewModel?.SaveLayout();

        // The last normal bounds, so a window closed maximized still reopens at its normal size. Read once the change is
        // over: Windows moves a window being maximized or minimized before the window's state says so.
        PositionChanged += (_, _) => Dispatcher.UIThread.Post(RememberNormalBounds);
        SizeChanged += (_, _) => Dispatcher.UIThread.Post(RememberNormalBounds);
    }

    private DialogBounds? _normalBounds;
    private bool _placementApplied;

    // The last of normal / maximized: a window closed minimized or full screen reopens as it would have come back.
    private bool _maximized;

    /// <summary>SH-08: any click on the documents sends a slid-out column away; on the drawing it does only that -
    /// the drawing never sees it, or a running tool would place something where the user only meant to dismiss the column
    /// (a tab or a table still gets its click). SH-12: any other click on the drawing collapses an Output panel that opened
    /// by itself and is not pinned.</summary>
    private void OnDocumentAreaPressed(object? sender, PointerPressedEventArgs e)
    {
        _swallowRelease = false; // a release that never came (capture lost) must not eat this click's
        if (ViewModel is not { } vm)
        {
            return;
        }

        var onDrawing = e.Source is Visual source && source.FindAncestorOfType<CadCanvasControl>(includeSelf: true) is not null;
        if (vm.IsAColumnSlidOut)
        {
            vm.HideSlidOutColumns();
            if (onDrawing)
            {
                _swallowRelease = true;
                e.Handled = true;
            }

            return;
        }

        if (onDrawing)
        {
            vm.Output.CollapseIfOpenedByItself();
        }
    }

    private void OnDocumentAreaReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_swallowRelease)
        {
            _swallowRelease = false;
            e.Handled = true;
        }
    }

    private bool _swallowRelease;

    private void RememberNormalBounds()
    {
        if (WindowState == WindowState.Normal && IsVisible)
        {
            _normalBounds = new DialogBounds(Position.X, Position.Y, ClientSize.Width, ClientSize.Height);
        }
    }

    /// <summary>The saved window bounds (SH-18), once, before the window first shows; a position no screen shows any
    /// more is not used.</summary>
    private void ApplyPlacement(MainWindowViewModel vm)
    {
        if (_placementApplied)
        {
            return;
        }

        _placementApplied = true;
        if (vm.WindowPlacement.Bounds is { } bounds)
        {
            DialogPlacement.Apply(this, bounds);
        }

        if (vm.WindowPlacement.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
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

        if (_backstage is not null)
        {
            _backstage.SettingsRequested -= OnBackstageSettings;
            _backstage.ExitRequested -= OnBackstageExit;
            _backstage.PropertyChanged -= OnBackstageChanged;
        }

        _backstage = ViewModel?.Backstage;
        if (_backstage is not null)
        {
            _backstage.SettingsRequested += OnBackstageSettings;
            _backstage.ExitRequested += OnBackstageExit;
            _backstage.PropertyChanged += OnBackstageChanged;
        }

        if (_ribbon is not null)
        {
            _ribbon.FileRequested -= OnRibbonFileRequested;
        }

        _ribbon = ViewModel?.Ribbon;
        if (_ribbon is not null)
        {
            _ribbon.FileRequested += OnRibbonFileRequested;
        }

        if (_help is not null)
        {
            _help.PropertyChanged -= OnHelpChanged;
        }

        _help = ViewModel?.Help;
        if (_help is not null)
        {
            _help.PropertyChanged += OnHelpChanged;
        }

        if (_commandLine is not null)
        {
            _commandLine.PropertyChanged -= OnCommandLinePropertyChanged;
        }

        _commandLine = ViewModel?.CommandLine;
        if (_commandLine is not null)
        {
            _commandLine.PropertyChanged += OnCommandLinePropertyChanged;
        }

        if (_shell is not null)
        {
            _shell.PropertyChanged -= OnShellChanged;
        }

        _shell = ViewModel;
        if (_shell is not null)
        {
            _shell.PropertyChanged += OnShellChanged;
            ApplyPlacement(_shell);
        }
    }

    private void OnCommandLinePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CommandLineViewModel.ActivePrompt))
        {
            if (ViewModel is { UsesCommandInput: false } asking && asking.CommandLine.ActivePrompt is not null)
            {
                Dispatcher.UIThread.Post(() => BackgroundTask.Run(AskInDialogAsync())); // after the step that asked has ended (its choice keys set)
                return;
            }

            if (ViewModel is { } vm && vm.CommandLine.ActivePrompt is not null && vm.CommandLine.ActiveChoiceKeys is null && !vm.CommandInput.IsOpen)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (ViewModel is { } currentVm && currentVm.CommandLine.ActivePrompt is not null && currentVm.CommandLine.ActiveChoiceKeys is null && !currentVm.CommandInput.IsOpen)
                    {
                        currentVm.CommandInput.Open(string.Empty);
                        CommandBoxInput.Focus();
                        CommandBoxInput.CaretIndex = 0;
                    }
                });
            }
        }
    }

    private bool _askingInDialog;

    /// <summary>
    /// CR-20: with the command input off, the waiting command's question is a dialog - typed text, or a button per one-letter
    /// answer - and each follow-up question another one, until the command is done; closing it cancels the command.
    /// </summary>
    private async Task AskInDialogAsync()
    {
        if (_askingInDialog || ViewModel is not { } vm)
        {
            return;
        }

        _askingInDialog = true;
        try
        {
            while (!vm.UsesCommandInput && vm.CommandLine.ActivePrompt is { } prompt)
            {
                var question = new CommandQuestionViewModel(vm.CommandLine.ActiveCommandName, prompt, vm.CommandLine.ActiveChoiceKeys, vm.CommandLine.ActiveValues);
                await new CommandQuestionDialog { DataContext = question }.ShowDialog(this).ConfigureAwait(true);
                if (question.Answer is not { } answer)
                {
                    vm.CommandLine.CancelCommand.Execute(null);
                    break;
                }

                vm.CommandLine.Answer(answer);
            }
        }
        finally
        {
            _askingInDialog = false;
            ActiveCanvas()?.Focus();
        }
    }

    /// <summary>The window entering or leaving full screen by itself (the OS, a restore) moves the view model's flag
    /// with it. Minimizing is not leaving: a full-screen window restored from the taskbar comes back full screen.</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != WindowStateProperty)
        {
            return;
        }

        var state = change.GetNewValue<WindowState>();
        if (state is WindowState.Normal or WindowState.Maximized)
        {
            _maximized = state == WindowState.Maximized;
        }

        if (ViewModel is not { } shell)
        {
            return;
        }

        if (state == WindowState.FullScreen && !shell.IsFullScreen)
        {
            var old = change.GetOldValue<WindowState>();
            _beforeFullScreen = old == WindowState.Minimized ? WindowState.Normal : old;
            shell.IsFullScreen = true;
        }
        else if (state is WindowState.Normal or WindowState.Maximized && shell.IsFullScreen)
        {
            shell.IsFullScreen = false;
        }
    }

    /// <summary>F11 (SH-18): full screen and back to the state the window had before.</summary>
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        // SH-08 / SH-14: a slid-out column that goes away (Ctrl+B, its pin) leaves no focus on what the user was clicking
        // in it, so letters typed next must reach the canvas.
        if (e.PropertyName is nameof(MainWindowViewModel.IsLeftColumnSlidOut) or nameof(MainWindowViewModel.IsRightColumnSlidOut))
        {
            if (sender is MainWindowViewModel { IsAColumnSlidOut: false } && FocusedCanvas() is null)
            {
                FocusCanvas();
            }

            return;
        }

        if (e.PropertyName != nameof(MainWindowViewModel.IsFullScreen) || sender is not MainWindowViewModel shell)
        {
            return;
        }

        if (shell.IsFullScreen && WindowState != WindowState.FullScreen)
        {
            _beforeFullScreen = WindowState;
            WindowState = WindowState.FullScreen;
        }
        else if (!shell.IsFullScreen && WindowState == WindowState.FullScreen)
        {
            WindowState = _beforeFullScreen;
        }
    }

    private void OnRibbonFileRequested(object? sender, EventArgs e) => ViewModel?.Backstage.OpenCommand.Execute(null);

    /// <summary>A Help sheet that opens takes the keyboard focus in its filter box, and gives it back to the canvas
    /// however it closed (Esc, the close button).</summary>
    private void OnHelpChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(HelpSheetViewModel.IsOpen) || sender is not HelpSheetViewModel help)
        {
            return;
        }

        if (help.IsOpen)
        {
            Dispatcher.UIThread.Post(() => HelpFilter.Focus());
        }
        else
        {
            FocusCanvas();
        }
    }

    private void OnBackstageSettings(object? sender, EventArgs e) => OnSettings(sender, new RoutedEventArgs());

    private void OnBackstageExit(object? sender, EventArgs e) => Close();

    /// <summary>The backstage takes the keyboard focus while it shows (so typed letters, Enter and Delete do not
    /// reach the hidden canvas), and gives it back however it closed (Esc, the back arrow, an action).</summary>
    private void OnBackstageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BackstageViewModel.IsOpen) || _backstage is null)
        {
            return;
        }

        if (_backstage.IsOpen)
        {
            Dispatcher.UIThread.Post(() => BackstageBack.Focus());
        }
        else
        {
            FocusCanvas();
        }
    }

    /// <summary>The canvas that has the keyboard focus, or null (a text box, grid or dialog has it).</summary>
    private CadCanvasControl? FocusedCanvas() => FocusManager?.GetFocusedElement() as CadCanvasControl;

    private bool IsTypingInTextBox() => FocusManager?.GetFocusedElement() is TextBox tb && tb != CommandBoxInput;

    private CadCanvasControl? ActiveCanvas()
    {
        if (FocusManager?.GetFocusedElement() is CadCanvasControl focused)
        {
            return focused;
        }

        if (_lastCanvas is { } last && TopLevel.GetTopLevel(last) is not null && last.IsVisible)
        {
            return last;
        }

        return DocumentArea.FindDescendantOfType<CadCanvasControl>();
    }

    private void OnWindowTextInput(object? sender, TextInputEventArgs e)
    {
        if (_swallowTextInput)
        {
            _swallowTextInput = false;
            e.Handled = true;
            return;
        }

        if (ViewModel is not { } vm || vm.CommandInput.IsOpen || IsTypingInTextBox() || ActiveCanvas() is null || string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        // CR-20: with the command input off nothing opens it - a command starts from its button or its letter.
        if (!vm.UsesCommandInput)
        {
            return;
        }

        // CR-05: "/" always opens the input; other characters only when a command waits for an answer or the CAD-style
        // typing is on - otherwise a letter is a shortcut (OnWindowKeyDown) and never text.
        var typing = vm.CadCommandTyping || vm.CommandLine.ActiveCommandName is not null;
        if (e.Text != "/" && !(typing && StartsCommandText(e.Text[0])))
        {
            return;
        }

        vm.CommandInput.Open(e.Text == "/" ? string.Empty : e.Text);
        e.Handled = true;
        CommandBoxInput.Focus();
        CommandBoxInput.CaretIndex = CommandBoxInput.Text?.Length ?? 0;
    }

    /// <summary>Letters, digits and the coordinate characters (@ for relative, &lt; for polar, signs) open the input.</summary>
    private static bool StartsCommandText(char c) => char.IsLetterOrDigit(c) || c is '@' or '-' or '.' or ',' or '<';

    private static IntPtr SuppressKeyboardMenuLoop(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const uint WmSysCommand = 0x0112;
        const int ScKeyMenu = 0xF100;

        // lParam 0 = started from the keyboard (Alt alone); Alt+Space (the window's system menu) has lParam ' '.
        if (msg == WmSysCommand && (wParam.ToInt64() & 0xFFF0) == ScKeyMenu && lParam == IntPtr.Zero)
        {
            handled = true;
        }

        return IntPtr.Zero;
    }

    /// <summary>SH-05 KeyTips: Alt pressed and released with no other key in between toggles them.</summary>
    private void OnWindowKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftAlt or Key.RightAlt && _altAlone && ViewModel is { } vm && !vm.Backstage.IsOpen && !vm.Palette.IsOpen)
        {
            vm.Ribbon.ToggleKeyTips();
            e.Handled = true;
        }

        _altAlone = false;
    }

    /// <summary>While KeyTips show, letters pick a tab / an item and Esc steps back; any other key hides them.</summary>
    private bool HandleKeyTipKey(MainWindowViewModel vm, KeyEventArgs e)
    {
        if (vm.Ribbon.KeyTipLevel == RibbonKeyTipLevel.None)
        {
            return false;
        }

        if (e.Key == Key.Escape)
        {
            vm.Ribbon.BackKeyTips();
        }
        else if (KeyLetter(e.Key) is { } letter)
        {
            vm.Ribbon.TypeKeyTip(letter);
            _swallowTextInput = true; // the same key also arrives as text input: not a command
        }
        else
        {
            vm.Ribbon.KeyTipLevel = RibbonKeyTipLevel.None;
            return false;
        }

        e.Handled = true;
        return true;
    }

    private static string? KeyLetter(Key key) => key switch
    {
        >= Key.A and <= Key.Z => ((char)('A' + (key - Key.A))).ToString(),
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        _ => null,
    };

    /// <summary>DP-G3 (CR-05): the letter of the key pressed, by its place on the keyboard - a Vietnamese input method
    /// (Telex, VNI) may turn the key into another character before the app sees it, the physical key stays.</summary>
    private static string? KeyLetter(KeyEventArgs e) =>
        e.PhysicalKey.ToString() is { Length: 1 } name && char.IsAsciiLetterUpper(name[0]) ? name : KeyLetter(e.Key);

    /// <summary>The key as a <see cref="Key"/> for the canvas tools, from its physical letter when it has one.</summary>
    private static Key ToolKeyOf(KeyEventArgs e) =>
        KeyLetter(e) is { Length: 1 } letter && char.IsAsciiLetterUpper(letter[0]) ? Key.A + (letter[0] - 'A') : e.Key;

    private void OnWindowEditKey(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm || FocusedCanvas() is null)
        {
            return;
        }

        // F2 (SR-TXT-01): edit the selected text in place; Ctrl+A (SR-HOME-06): select all on the page.
        var command = e.KeyModifiers switch
        {
            KeyModifiers.None when e.Key == Key.F2 => "EDITTEXT",
            KeyModifiers.None when e.Key == Key.Insert => "PLACEPART", // the Insert dialog, as P
            KeyModifiers.Control => e.Key switch { Key.C => "COPY", Key.X => "CUT", Key.V => "PASTE", Key.D => "DUPLICATE", Key.F => "FIND", Key.H => "FINDREPLACE", Key.A => "SELECTALL", _ => null },
            _ => null,
        };
        if (command is not null)
        {
            vm.CommandLine.Invoke(command);
            e.Handled = true;
        }
    }

    private void OnWindowDeleteKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift && ViewModel is { } vm)
        {
            // Shift+Del (SE-09) deletes the devices of the selected symbols as well.
            if (e.KeyModifiers == KeyModifiers.Shift)
            {
                vm.CommandLine.Invoke("DELETEDEVICE");
            }
            else
            {
                vm.DeleteSelectionCommand.Execute(null);
            }

            e.Handled = true;
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        _altAlone = e.Key is Key.LeftAlt or Key.RightAlt;
        _swallowTextInput = false; // a KeyTip letter whose text input never arrived must not eat the next character
        if (ViewModel is { } kvm && HandleKeyTipKey(kvm, e))
        {
            return;
        }

        // SH-10: Ctrl+Tab / Ctrl+Shift+Tab cycle the document tabs (handled here, before Tab moves the focus); not
        // while the backstage, the palette or a Help sheet covers them.
        if (e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.Control or (KeyModifiers.Control | KeyModifiers.Shift)
            && ViewModel is { Backstage.IsOpen: false, Palette.IsOpen: false, Help.IsOpen: false } tvm)
        {
            tvm.CycleDocument(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : +1);
            e.Handled = true;
            return;
        }

        // SH-17: Ctrl+, opens the settings.
        if (e.Key == Key.OemComma && e.KeyModifiers == KeyModifiers.Control)
        {
            OnSettings(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        // A Help sheet: Esc closes it (the palette over it closes first); Delete must not act on the drawing behind it.
        if (ViewModel is { Help.IsOpen: true } hvm && !hvm.Palette.IsOpen)
        {
            if (e.Key == Key.Escape)
            {
                hvm.Help.CloseCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Delete && FocusedCanvas() is not null)
            {
                e.Handled = true;
                return;
            }
        }

        // SH-07: Esc returns from the File backstage, wherever the focus is (the palette over it closes first);
        // Delete must not delete the selection hidden behind it.
        if (ViewModel is { Backstage.IsOpen: true } bvm && !bvm.Palette.IsOpen)
        {
            if (e.Key == Key.Escape)
            {
                bvm.Backstage.CloseCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                return;
            }
        }

        if (ViewModel is not { } vm || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var canvas = ActiveCanvas();
        var typingInTextBox = IsTypingInTextBox();

        if (e.Key is Key.Escape)
        {
            if (vm.CommandInput.IsOpen)
            {
                vm.CommandInput.Escape();
                FocusCanvas();
                e.Handled = true;
                return;
            }

            if (vm.CommandLine.ActiveCommandName is not null)
            {
                vm.CommandInput.Escape();
                FocusCanvas();
                e.Handled = true;
                return;
            }

            if (canvas is not null)
            {
                vm.CommandInput.Escape(); // not handled: the canvas cancels its tool too
                FocusCanvas();
                return;
            }
        }

        if (typingInTextBox || canvas is null)
        {
            return;
        }

        if (!vm.CommandInput.IsOpen)
        {
            // CR-05: a question with one-letter answers ([S]plice / [A]llow / [C]ancel) takes the letter, no Enter.
            if (KeyLetter(e) is { Length: 1 } answer && vm.CommandLine.AnswerChoice(answer[0]))
            {
                _swallowTextInput = true;
                e.Handled = true;
                return;
            }

            // A command waiting for typed text (PD's "which device?") owns the keys: R3 is a tag, not a turn.
            if (vm.CommandLine.ActiveCommandName is null)
            {
                canvas.ToolKeyModifiers = e.KeyModifiers; // Shift+R turns the other way (DP-G3)
                var key = ToolKeyOf(e);
                if (canvas.ToolKey?.Invoke(key) == true
                    || (!vm.CadCommandTyping && key is >= Key.A and <= Key.Z && vm.CommandLine.RunHotkey(KeyLetter(key)!)))
                {
                    _swallowTextInput = true; // the same key also arrives as text input: not a command
                    e.Handled = true;
                    return;
                }
            }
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
        // Alt held while moving over a document is free drawing (CV-05), not "Alt alone" asking for the KeyTips. Elsewhere
        // a hand resting on the mouse must not cost the keyboard its KeyTips.
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            _altAlone = false;
        }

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

    /// <summary>File ▸ Settings (SH-21): every registered settings page.</summary>
    private async void OnSettings(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            await viewModel.ShowSettingsAsync();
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
        if (await viewModel.ResolveEverythingAsync())
        {
            _confirmedClose = true;
            viewModel.SaveOnClose(_normalBounds, _maximized);
            Close();
        }
    }
}
