// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Input;
using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Drawing;
using DrawKey = Dcad.Drawing.ToolKey;
using DrawModifiers = Dcad.Drawing.ToolModifiers;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// ADR 0022 decision 4: the one adapter from a <see cref="CadCanvasControl"/> to a <see cref="DrawingController"/>. It turns the
/// control's pointer and keys (in world mm) into the controller's gestures, and shows what the controller says - the rubber band, the
/// window, the outlines of the selection, a preview the host would refuse, the object snap the pointer is on - through the control's <see cref="InteractionState"/>. It
/// holds no rule and no data: a host's view makes one, and disposes it when its canvas goes.
/// <para>Keys: a tool's letter arms the host's tool; while drawing, digits, <c>.</c> <c>,</c> <c>-</c> <c>@</c> <c>&lt;</c> type a
/// point (<see cref="TypedPoint"/>); R turns, M mirrors, Del deletes, Ctrl+A selects all, Enter / Backspace go to the
/// tool, the arrows nudge by a grid step (Shift: ten), Esc and a right click end what is going on.</para>
/// </summary>
public sealed class DrawingCanvasBinding : IDisposable
{
    /// <summary>How near, in screen pixels, a press must be to a shape to pick it.</summary>
    public const double PickPixels = 6;

    private readonly CadCanvasControl _canvas;
    private readonly DrawingController _drawing;
    private readonly InteractionState _state;

    public DrawingCanvasBinding(CadCanvasControl canvas, DrawingController drawing, InteractionState state)
    {
        _canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        _drawing = drawing ?? throw new ArgumentNullException(nameof(drawing));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _state.Viewport = canvas.Viewport;
        canvas.CadPointerPressed += OnPressed;
        canvas.CadPointerMoved += OnMoved;
        canvas.CadPointerReleased += OnReleased;
        canvas.CadCancelRequested += OnCancel;
        canvas.PropertyChanged += OnCanvasPropertyChanged;
        canvas.ToolKey = OnKey;
        canvas.ArrowKey = OnArrow;
        drawing.Changed += OnDrawingChanged;
        Show(drawing, state);
    }

    public void Dispose()
    {
        _canvas.CadPointerPressed -= OnPressed;
        _canvas.CadPointerMoved -= OnMoved;
        _canvas.CadPointerReleased -= OnReleased;
        _canvas.CadCancelRequested -= OnCancel;
        _canvas.PropertyChanged -= OnCanvasPropertyChanged;
        _canvas.ToolKey = null;
        _canvas.ArrowKey = null;
        _drawing.Changed -= OnDrawingChanged;
    }

    /// <summary>The keys held, as the drawing kit names them.</summary>
    public static DrawModifiers Modifiers(KeyModifiers keys) =>
        (keys.HasFlag(KeyModifiers.Shift) ? DrawModifiers.Shift : DrawModifiers.None)
        | (keys.HasFlag(KeyModifiers.Alt) ? DrawModifiers.Alt : DrawModifiers.None)
        | (keys.HasFlag(KeyModifiers.Control) ? DrawModifiers.Ctrl : DrawModifiers.None);

    /// <summary>The character of a typed point a key gives (digits, <c>.</c> <c>,</c> <c>-</c>, Shift+2 <c>@</c>, Shift+comma
    /// <c>&lt;</c>), or null.</summary>
    public static char? TypedChar(Key key, KeyModifiers modifiers)
    {
        var shift = modifiers.HasFlag(KeyModifiers.Shift);
        return key switch
        {
            global::Avalonia.Input.Key.D2 when shift => '@',
            global::Avalonia.Input.Key.OemComma when shift => '<',
            _ when shift || modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Alt) => null,
            >= global::Avalonia.Input.Key.D0 and <= global::Avalonia.Input.Key.D9 => (char)('0' + (key - global::Avalonia.Input.Key.D0)),
            >= global::Avalonia.Input.Key.NumPad0 and <= global::Avalonia.Input.Key.NumPad9 => (char)('0' + (key - global::Avalonia.Input.Key.NumPad0)),
            global::Avalonia.Input.Key.OemPeriod or global::Avalonia.Input.Key.Decimal => '.',
            global::Avalonia.Input.Key.OemComma => ',',
            global::Avalonia.Input.Key.OemMinus or global::Avalonia.Input.Key.Subtract => '-',
            _ => null,
        };
    }

    /// <summary>What a key does on a drawing canvas; true = it was taken. Public for the tests (a key needs no window).</summary>
    public static bool Key(DrawingController drawing, Key key, KeyModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        if (TypedChar(key, modifiers) is { } typed && drawing.TypeChar(typed))
        {
            return true; // a length, an angle or a point for the tool (CR-35 step 6d)
        }

        switch (key)
        {
            case global::Avalonia.Input.Key.Delete:
                drawing.Delete();
                return true;
            case global::Avalonia.Input.Key.Enter:
                drawing.Key(DrawKey.Enter);
                return true;
            case global::Avalonia.Input.Key.Back:
                drawing.Key(DrawKey.Backspace);
                return true;
            case global::Avalonia.Input.Key.A when modifiers.HasFlag(KeyModifiers.Control):
                drawing.SelectAll();
                return true;
        }

        if (key is < global::Avalonia.Input.Key.A or > global::Avalonia.Input.Key.Z || modifiers.HasFlag(KeyModifiers.Control))
        {
            return false;
        }

        var letter = key.ToString()[0];
        if (drawing.KeyTool(letter))
        {
            return true;
        }

        switch (letter)
        {
            case 'R':
                drawing.Turn();
                return true;
            case 'M':
                drawing.Mirror();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Puts what the controller shows into an interaction state a canvas draws. Public for the tests.</summary>
    public static void Show(DrawingController drawing, InteractionState state)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(state);
        if (drawing.Window is { } window)
        {
            state.ToolPreviews = null;
            state.ShowSelectionBox(new Point2(window.MinX, window.MinY), new Point2(window.MaxX, window.MaxY));
        }
        else
        {
            state.ToolPreview = null;
            var preview = drawing.Preview;
            state.ToolPreviews = preview.Count > 0 ? preview : null;
        }

        state.ToolPreviewRefused = drawing.DragRefused;
        state.Outlines = drawing.SelectionOutlines;
        state.Grips = drawing.Grips;
        state.Snap = SnapResult.Of(drawing.SnapMark);
    }

    private bool OnKey(Key key) => Key(_drawing, key, _canvas.ToolKeyModifiers);

    private bool OnArrow(int dx, int dy, KeyModifiers modifiers)
    {
        if (_drawing.Selection.Count == 0)
        {
            return false; // the arrows pan the view
        }

        var step = _drawing.Grid.Step * (modifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1);
        _drawing.Nudge(new Point2(dx * step, dy * step));
        return true;
    }

    private double Tolerance => PickPixels / Math.Max(_canvas.Viewport.Zoom, 0.01);

    private void OnPressed(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            _canvas.Focus();
            _drawing.Press(e.WorldPoint, Modifiers(e.KeyModifiers), Tolerance);
        }
        else if (e.ChangedButton == MouseButton.Right)
        {
            _drawing.Escape();
        }
    }

    private void OnMoved(object? sender, CadPointerEventArgs e) => _drawing.Move(e.WorldPoint, Modifiers(e.KeyModifiers), Tolerance);

    private void OnReleased(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            _drawing.Release(e.WorldPoint, Modifiers(e.KeyModifiers));
        }
    }

    private void OnCancel(object? sender, EventArgs e) => _drawing.Escape();

    private void OnCanvasPropertyChanged(object? sender, global::Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == CadCanvasControl.ViewportProperty)
        {
            _state.Viewport = _canvas.Viewport;
        }
    }

    private void OnDrawingChanged(object? sender, EventArgs e) => Show(_drawing, _state);
}
