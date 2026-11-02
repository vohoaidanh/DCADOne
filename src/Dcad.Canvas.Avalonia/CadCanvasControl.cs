// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;
using RenderOptions = Dcad.Canvas.Rendering.RenderOptions;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// Hosts a <see cref="Rendering.Scene"/> via a custom draw operation (<see cref="CadDrawOperation"/>,
/// the only class touching the Skia lease API). Handles pan (middle-button drag) and zoom-at-cursor
/// (wheel) itself; forwards other pointer input as <see cref="CadPointerEventArgs"/> for a host
/// view-model to route to a tool. See docs/03-architecture.md section 4 (M5-T1).
/// </summary>
[SuppressMessage("Design", "CA1001", Justification = "An Avalonia control is never disposed; the cache is released when the control leaves the visual tree (OnDetachedFromVisualTree).")]
public sealed class CadCanvasControl : Control
{
    private const double MinZoom = 0.02;
    private const double MaxZoom = 100.0;

    public static readonly StyledProperty<Scene?> SceneProperty =
        AvaloniaProperty.Register<CadCanvasControl, Scene?>(nameof(Scene));

    public static readonly StyledProperty<Viewport> ViewportProperty =
        AvaloniaProperty.Register<CadCanvasControl, Viewport>(nameof(Viewport), new Viewport(Point2.Origin, 1, 1, 1));

    public static readonly StyledProperty<SheetTemplate?> TemplateProperty =
        AvaloniaProperty.Register<CadCanvasControl, SheetTemplate?>(nameof(Template));

    public static readonly StyledProperty<Sheet?> SheetProperty =
        AvaloniaProperty.Register<CadCanvasControl, Sheet?>(nameof(Sheet));

    public static readonly StyledProperty<InteractionState?> InteractionStateProperty =
        AvaloniaProperty.Register<CadCanvasControl, InteractionState?>(nameof(InteractionState));

    private BaseLayerCache _baseLayer = new();
    private bool _panning;
    private Point _panScreenStart;
    private Viewport _panViewportStart;

    static CadCanvasControl()
    {
        AffectsRender<CadCanvasControl>(SceneProperty, ViewportProperty, TemplateProperty, SheetProperty);
        BoundsProperty.Changed.AddClassHandler<CadCanvasControl>((control, _) => control.OnBoundsChanged());
        InteractionStateProperty.Changed.AddClassHandler<CadCanvasControl>((control, e) => control.OnInteractionStateChanged(e));
        ViewportProperty.Changed.AddClassHandler<CadCanvasControl>((control, e) => control.OnViewportChanged(e));
    }

    public CadCanvasControl()
    {
        Focusable = true;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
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

    /// <summary>The sheet border, zone grid and title block are drawn when both this and <see cref="Sheet"/> are set.</summary>
    public SheetTemplate? Template
    {
        get => GetValue(TemplateProperty);
        set => SetValue(TemplateProperty, value);
    }

    public Sheet? Sheet
    {
        get => GetValue(SheetProperty);
        set => SetValue(SheetProperty, value);
    }

    /// <summary>Selection, hover, snap and tool-preview state, drawn as the overlay/interaction layers. Redraws on <see cref="Interaction.InteractionState.Changed"/>.</summary>
    public InteractionState? InteractionState
    {
        get => GetValue(InteractionStateProperty);
        set => SetValue(InteractionStateProperty, value);
    }

    /// <summary>Raised for a non-panning pointer press, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerPressed;

    /// <summary>Raised for a non-panning pointer move, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerMoved;

    /// <summary>Raised for a non-panning pointer release, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerReleased;

    /// <summary>
    /// Raised when Escape is pressed, for a host to call the active tool's <c>ITool.Cancel</c> (the
    /// control has no reference to the active tool itself). See docs/07-ui-ux.md section 4 (Esc = SELECT/cancel).
    /// </summary>
    public event EventHandler? CadCancelRequested;

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        context.Custom(new CadDrawOperation(
            new Rect(Bounds.Size), Scene, Viewport, Template, Sheet, InteractionState?.Snapshot() ?? InteractionFrame.Empty, _baseLayer,
            ActualThemeVariant == ThemeVariant.Dark ? RenderOptions.Dark : RenderOptions.Default));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        // Frees the cached picture of a hidden tab; an operation still queued with the old cache draws uncached.
        _baseLayer.Dispose();
        _baseLayer = new BaseLayerCache();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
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

        CadPointerPressed?.Invoke(
            this,
            new CadPointerEventArgs(ToWorld(point.Position), point.Properties.PointerUpdateKind.GetMouseButton(), e.KeyModifiers, e.ClickCount));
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

        CadPointerMoved?.Invoke(this, new CadPointerEventArgs(ToWorld(position), keyModifiers: e.KeyModifiers));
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

        CadPointerReleased?.Invoke(
            this,
            new CadPointerEventArgs(ToWorld(e.GetPosition(this)), e.InitialPressMouseButton, e.KeyModifiers));
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_panning)
        {
            _panning = false;
            Cursor = Cursor.Default;
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (InteractionState is { } state && (state.Hover is not null || state.Snap is not null))
        {
            state.Hover = null;
            state.Snap = null;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            CadCancelRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var factor = Math.Pow(1.1, e.Delta.Y);
        var targetZoom = Math.Clamp(Viewport.Zoom * factor, MinZoom, MaxZoom);
        var actualFactor = targetZoom / Viewport.Zoom;
        if (Math.Abs(actualFactor - 1.0) > 1e-9)
        {
            SetCurrentValue(ViewportProperty, Viewport.ZoomAt(ToPoint2(e.GetPosition(this)), actualFactor));
        }

        e.Handled = true;
    }

    private void OnInteractionStateChanged(AvaloniaPropertyChangedEventArgs e)
    {
        if (e.OldValue is InteractionState oldState)
        {
            oldState.Changed -= OnInteractionStateUpdated;
        }

        if (e.NewValue is InteractionState newState)
        {
            newState.Changed += OnInteractionStateUpdated;
            if (!Viewport.Equals(newState.Viewport))
            {
                SetCurrentValue(ViewportProperty, newState.Viewport);
            }
        }

        InvalidateVisual();
    }

    /// <summary>
    /// Keeps <see cref="InteractionState.Viewport"/> (what tools and <c>SnapEngine</c> read) in sync
    /// with this control's own <see cref="Viewport"/> (what pan/zoom/resize write), in both
    /// directions: a host setting <see cref="InteractionState.Viewport"/> (e.g. "zoom to fit") must
    /// move the canvas, and the canvas panning/zooming must update the tolerance SnapEngine computes
    /// in world units from the current zoom.
    /// </summary>
    private void OnInteractionStateUpdated()
    {
        if (InteractionState is { } state && !Viewport.Equals(state.Viewport))
        {
            SetCurrentValue(ViewportProperty, state.Viewport);
        }

        InvalidateVisual();
    }

    private void OnViewportChanged(AvaloniaPropertyChangedEventArgs e)
    {
        if (InteractionState is { } state && e.NewValue is Viewport newViewport && !state.Viewport.Equals(newViewport))
        {
            state.Viewport = newViewport;
        }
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
