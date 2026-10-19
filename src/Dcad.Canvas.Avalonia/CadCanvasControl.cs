// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Dcad.Canvas.Rendering;
using Dcad.Core;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// Hosts a <see cref="Rendering.Scene"/> via a custom draw operation (<see cref="CadDrawOperation"/>,
/// the only class touching the Skia lease API). Handles pan (middle-button drag) and zoom-at-cursor
/// (wheel) itself; forwards other pointer input as <see cref="CadPointerEventArgs"/> for a host
/// view-model to route to a tool. See docs/03-architecture.md section 4 (M5-T1).
/// </summary>
public sealed class CadCanvasControl : Control
{
    public static readonly StyledProperty<Scene?> SceneProperty =
        AvaloniaProperty.Register<CadCanvasControl, Scene?>(nameof(Scene));

    public static readonly StyledProperty<Viewport> ViewportProperty =
        AvaloniaProperty.Register<CadCanvasControl, Viewport>(nameof(Viewport), new Viewport(Point2.Origin, 1, 1, 1));

    private bool _panning;
    private Point _panScreenStart;
    private Viewport _panViewportStart;

    static CadCanvasControl()
    {
        AffectsRender<CadCanvasControl>(SceneProperty, ViewportProperty);
        BoundsProperty.Changed.AddClassHandler<CadCanvasControl>((control, _) => control.OnBoundsChanged());
    }

    public Scene? Scene
    {
        get => GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public Viewport Viewport
    {
        get => GetValue(ViewportProperty);
        set => SetValue(ViewportProperty, value);
    }

    /// <summary>Raised for a non-panning pointer press, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerPressed;

    /// <summary>Raised for a non-panning pointer move, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerMoved;

    /// <summary>Raised for a non-panning pointer release, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerReleased;

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        context.Custom(new CadDrawOperation(new Rect(Bounds.Size), Scene, Viewport));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsMiddleButtonPressed)
        {
            _panning = true;
            _panScreenStart = point.Position;
            _panViewportStart = Viewport;
            Cursor = new Cursor(StandardCursorType.SizeAll);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        CadPointerPressed?.Invoke(this, new CadPointerEventArgs(ToWorld(point.Position)));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_panning)
        {
            SetCurrentValue(ViewportProperty, _panViewportStart.Pan(ToPoint2(_panScreenStart), ToPoint2(position)));
            return;
        }

        CadPointerMoved?.Invoke(this, new CadPointerEventArgs(ToWorld(position)));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_panning)
        {
            _panning = false;
            Cursor = Cursor.Default;
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }

        CadPointerReleased?.Invoke(this, new CadPointerEventArgs(ToWorld(e.GetPosition(this))));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var factor = Math.Pow(1.1, e.Delta.Y);
        SetCurrentValue(ViewportProperty, Viewport.ZoomAt(ToPoint2(e.GetPosition(this)), factor));
        e.Handled = true;
    }

    private void OnBoundsChanged()
    {
        var size = Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        SetCurrentValue(ViewportProperty, Viewport with { ScreenWidth = size.Width, ScreenHeight = size.Height });
    }

    private Point2 ToWorld(Point screenPoint) => Viewport.ScreenToWorld(ToPoint2(screenPoint));

    private static Point2 ToPoint2(Point p) => new(p.X, p.Y);
}
