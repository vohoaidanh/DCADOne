// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Dcad.Canvas.Avalonia;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>
/// The canvas of the part editor and of the symbol editor joined to the view model they share (CE-02, CE-10): pointer, keys,
/// zoom and fit. One class, so the two screens draw alike.
/// </summary>
internal sealed class EditorCanvas
{
    private readonly CadCanvasControl _canvas;
    private PartEditorViewModel? _viewModel;

    public EditorCanvas(CadCanvasControl canvas, TextBlock pointerText, TextBlock zoomText)
    {
        _canvas = canvas;
        canvas.CadPointerPressed += OnPressed;
        canvas.CadPointerMoved += (_, e) =>
        {
            pointerText.Text = string.Create(CultureInfo.InvariantCulture, $"X {e.WorldPoint.X:0.##}  Y {e.WorldPoint.Y:0.##}");
            _viewModel?.PointerMoved(e.WorldPoint, Modifiers(e.KeyModifiers), Tolerance);
        };
        canvas.CadPointerReleased += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                _viewModel?.PointerReleased(e.WorldPoint, Modifiers(e.KeyModifiers));
            }
        };
        canvas.CadCancelRequested += (_, _) => _viewModel?.Cancel();

        // CE-10: every letter is the editor's while its canvas has the focus (the window asks the canvas first), so a
        // page's one-key command never runs here.
        canvas.ToolKey = key => _viewModel is { } vm
            && ((DrawingCanvasBinding.TypedChar(key, canvas.ToolKeyModifiers) is { } typed && vm.TypeChar(typed))
                || (KeyName(key) is { } name && vm.KeyPressed(name, ToolModifiers.None)));
        canvas.ViewportSized += (_, _) => Fit();
        canvas.PropertyChanged += (_, e) =>
        {
            if (e.Property == CadCanvasControl.ViewportProperty && _viewModel is not null)
            {
                _viewModel.Interaction.Viewport = canvas.Viewport;
                zoomText.Text = string.Create(CultureInfo.InvariantCulture, $"{100 * canvas.Viewport.Zoom / Dcad.Canvas.Viewport.FullSizeZoom:0}%");
            }
        };
    }

    /// <summary>The editor shown; null when its view goes.</summary>
    public PartEditorViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (_viewModel is not null)
            {
                _viewModel.FitRequested -= OnFitRequested;
            }

            _viewModel = value;
            if (_viewModel is not null)
            {
                _viewModel.FitRequested += OnFitRequested;
                Fit();
            }
        }
    }

    /// <summary>Ctrl+9, and the keys with a modifier while the canvas has the focus; true when taken.</summary>
    public bool KeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.D9 && e.KeyModifiers == KeyModifiers.Control)
        {
            Fit();
            return true;
        }

        if (!ReferenceEquals(e.Source, _canvas) || _viewModel is not { } vm)
        {
            return false;
        }

        var name = e.Key == Key.A && e.KeyModifiers == KeyModifiers.Control ? "CtrlA"
            : e.KeyModifiers is KeyModifiers.Alt or KeyModifiers.Shift ? KeyName(e.Key) : null;
        return name is not null && vm.KeyPressed(name, Modifiers(e.KeyModifiers));
    }

    /// <summary>CE-03: the drawing fitted with a margin (Ctrl+9, a function shown, the canvas sized).</summary>
    public void Fit()
    {
        if (_viewModel is null || _canvas.Viewport.ScreenWidth <= 0 || _canvas.Viewport.ScreenHeight <= 0)
        {
            return;
        }

        _canvas.Viewport = _canvas.Viewport.FitToRect(ComponentScene.Extent(_viewModel.Scene));
    }

    /// <summary>About 6 screen pixels around the pointer, in world mm.</summary>
    private double Tolerance => 6 / Math.Max(_canvas.Viewport.Zoom, 0.01);

    private void OnFitRequested(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Fit);

    private void OnPressed(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            _viewModel?.PointerPressed(e.WorldPoint, Modifiers(e.KeyModifiers), e.ClickCount, Tolerance);
        }
        else if (e.ChangedButton == MouseButton.Right)
        {
            _viewModel?.Cancel(); // CE-11: right click ends what is in progress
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
}
