// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;
using RenderOptions = Dcad.Canvas.Rendering.RenderOptions;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// Hosts a <see cref="Rendering.Scene"/> via a custom draw operation (<see cref="CadDrawOperation"/>,
/// the only class touching the Skia lease API). Handles pan (middle-button or Space + left drag, Shift+wheel, the arrow
/// keys with nothing selected) and zoom-at-cursor (wheel) itself; forwards other pointer input as <see cref="CadPointerEventArgs"/> for a host
/// view-model to route to a tool. See docs/03-architecture.md section 4 (M5-T1).
/// </summary>
[SuppressMessage("Design", "CA1001", Justification = "An Avalonia control is never disposed; the cache is released when the control leaves the visual tree (OnDetachedFromVisualTree).")]
public sealed class CadCanvasControl : Control
{
    private static readonly Lazy<Cursor> HandCursor = new(() => new Cursor(StandardCursorType.Hand)); // Space repeats: one cursor, not one per key
    private const double WheelZoomStep = 1.2; // CV-01
    private const double WheelPanPixels = 60;
    private const double ArrowPanFraction = 0.1;
    private static readonly TimeSpan ZoomAnimation = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan ZoomFrame = TimeSpan.FromMilliseconds(16);

    public static readonly StyledProperty<Scene?> SceneProperty =
        AvaloniaProperty.Register<CadCanvasControl, Scene?>(nameof(Scene));

    public static readonly StyledProperty<Viewport> ViewportProperty =
        AvaloniaProperty.Register<CadCanvasControl, Viewport>(nameof(Viewport), new Viewport(Point2.Origin, 1, 1, 1));

    public static readonly StyledProperty<PlotFrame?> PlotFrameProperty =
        AvaloniaProperty.Register<CadCanvasControl, PlotFrame?>(nameof(PlotFrame));

    public static readonly StyledProperty<Sheet?> SheetProperty =
        AvaloniaProperty.Register<CadCanvasControl, Sheet?>(nameof(Sheet));

    /// <summary>CR-25: the project, for the title block's fields (as printed).</summary>
    public static readonly StyledProperty<ProjectDocument?> DocumentProperty =
        AvaloniaProperty.Register<CadCanvasControl, ProjectDocument?>(nameof(Document));

    public static readonly StyledProperty<InteractionState?> InteractionStateProperty =
        AvaloniaProperty.Register<CadCanvasControl, InteractionState?>(nameof(InteractionState));

    public static readonly StyledProperty<double?> GridStepMmProperty =
        AvaloniaProperty.Register<CadCanvasControl, double?>(nameof(GridStepMm));

    /// <summary>D-94: a drawing with no page is drawn on paper everywhere (<see cref="RenderOptions.Board"/>).</summary>
    public static readonly StyledProperty<bool> IsBoardProperty =
        AvaloniaProperty.Register<CadCanvasControl, bool>(nameof(IsBoard));

    public static readonly StyledProperty<Cursor?> ToolCursorProperty =
        AvaloniaProperty.Register<CadCanvasControl, Cursor?>(nameof(ToolCursor));

    public static readonly StyledProperty<bool> SmoothZoomProperty =
        AvaloniaProperty.Register<CadCanvasControl, bool>(nameof(SmoothZoom));

    /// <summary>CR-36 e: a plot frame's texts as they are written (<see cref="RenderOptions.ShowExpressions"/>).</summary>
    public static readonly StyledProperty<bool> ShowExpressionsProperty =
        AvaloniaProperty.Register<CadCanvasControl, bool>(nameof(ShowExpressions));

    /// <summary>ST-04 *Grid style: Lines* (<see cref="RenderOptions.GridLines"/>).</summary>
    public static readonly StyledProperty<bool> GridLinesProperty =
        AvaloniaProperty.Register<CadCanvasControl, bool>(nameof(GridLines));

    /// <summary>ST-03: a full-size crosshair follows the pointer.</summary>
    public static readonly StyledProperty<bool> ShowCrosshairProperty =
        AvaloniaProperty.Register<CadCanvasControl, bool>(nameof(ShowCrosshair));

    private Point? _crosshairAt;

    private BaseLayerCache _baseLayer = new();
    private bool _panning;
    private Point _panScreenStart;
    private Viewport _panViewportStart;
    private bool _spacePanned;
    private bool _spaceHeld;
    private DispatcherTimer? _zoomTimer;
    private bool _applyingZoom;
    private double _zoomFrom;
    private double _zoomTarget;
    private Point2 _zoomPivot;
    private long _zoomStart;

    static CadCanvasControl()
    {
        AffectsRender<CadCanvasControl>(SceneProperty, ViewportProperty, PlotFrameProperty, SheetProperty, DocumentProperty, GridStepMmProperty, IsBoardProperty, GridLinesProperty, ShowExpressionsProperty, ShowCrosshairProperty);
        BoundsProperty.Changed.AddClassHandler<CadCanvasControl>((control, _) => control.OnBoundsChanged());
        InteractionStateProperty.Changed.AddClassHandler<CadCanvasControl>((control, e) => control.OnInteractionStateChanged(e));
        ViewportProperty.Changed.AddClassHandler<CadCanvasControl>((control, e) => control.OnViewportChanged(e));
        ToolCursorProperty.Changed.AddClassHandler<CadCanvasControl>((control, _) => control.ShowCursor());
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
    public PlotFrame? PlotFrame
    {
        get => GetValue(PlotFrameProperty);
        set => SetValue(PlotFrameProperty, value);
    }

    public Sheet? Sheet
    {
        get => GetValue(SheetProperty);
        set => SetValue(SheetProperty, value);
    }

    public ProjectDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>Selection, hover, snap and tool-preview state, drawn as the overlay/interaction layers. Redraws on <see cref="Interaction.InteractionState.Changed"/>.</summary>
    public InteractionState? InteractionState
    {
        get => GetValue(InteractionStateProperty);
        set => SetValue(InteractionStateProperty, value);
    }

    /// <summary>The step of the grid drawn on the paper, or null for no grid (CV-04).</summary>
    public bool ShowExpressions
    {
        get => GetValue(ShowExpressionsProperty);
        set => SetValue(ShowExpressionsProperty, value);
    }

    public bool IsBoard
    {
        get => GetValue(IsBoardProperty);
        set => SetValue(IsBoardProperty, value);
    }

    public double? GridStepMm
    {
        get => GetValue(GridStepMmProperty);
        set => SetValue(GridStepMmProperty, value);
    }

    /// <summary>The cursor of the running tool (CV-06), shown whenever the canvas is not panning.</summary>
    public Cursor? ToolCursor
    {
        get => GetValue(ToolCursorProperty);
        set => SetValue(ToolCursorProperty, value);
    }

    /// <summary>The wheel eases to the new zoom over 120 ms instead of jumping there (CV-01).</summary>
    public bool SmoothZoom
    {
        get => GetValue(SmoothZoomProperty);
        set => SetValue(SmoothZoomProperty, value);
    }

    public bool GridLines
    {
        get => GetValue(GridLinesProperty);
        set => SetValue(GridLinesProperty, value);
    }

    public bool ShowCrosshair
    {
        get => GetValue(ShowCrosshairProperty);
        set => SetValue(ShowCrosshairProperty, value);
    }

    /// <summary>The control has its real size and <see cref="Viewport"/> knows it: a host can now fit the view (CV-02).</summary>
    public event EventHandler? ViewportSized;

    /// <summary>Raised for a non-panning pointer press, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerPressed;

    /// <summary>Raised for a non-panning pointer move, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerMoved;

    /// <summary>Raised for a non-panning pointer release, in world coordinates.</summary>
    public event EventHandler<CadPointerEventArgs>? CadPointerReleased;

    /// <summary>The press is over, whether or not a release came: after <see cref="CadPointerReleased"/>, or alone when another
    /// window took the pointer or the control left the screen.</summary>
    public event EventHandler? CadPointerCaptureLost;

    /// <summary>
    /// Raised when Escape is pressed, for a host to call the active tool's <c>ITool.Cancel</c> (the
    /// control has no reference to the active tool itself). See docs/07-ui-ux.md section 4 (Esc = SELECT/cancel).
    /// </summary>
    public event EventHandler? CadCancelRequested;

    /// <summary>An arrow key, with its direction in world axes (up is +Y), asked before it pans the view; true = it took the
    /// key, as a nudge of the selection does (SE-06).</summary>
    public Func<int, int, KeyModifiers, bool>? ArrowKey { get; set; }

    /// <summary>Space went down and up without panning: a key for the running tool.</summary>
    public event EventHandler? SpaceTapped;

    /// <summary>
    /// A key for the running tool (a letter, Tab, Enter...), asked before the key becomes command text or moves the focus; true = it took
    /// the key. The window asks it, since the control hears a key only after the window has.
    /// </summary>
    public Func<Key, bool>? ToolKey { get; set; }

    /// <summary>The modifier keys held with the key <see cref="ToolKey"/> is asked about, or with the Space just tapped
    /// (Shift+R, Shift+Space turn the other way).</summary>
    public KeyModifiers ToolKeyModifiers { get; set; }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        context.Custom(new CadDrawOperation(
            new Rect(Bounds.Size), Scene, Viewport, PlotFrame, Sheet, InteractionState?.Snapshot() ?? InteractionFrame.Empty, _baseLayer,
            (ActualThemeVariant == ThemeVariant.Dark ? RenderOptions.Dark : RenderOptions.Default) with { GridStepMm = GridStepMm, Board = IsBoard, GridLines = GridLines, ShowExpressions = ShowExpressions }, Document));
        if (ShowCrosshair && _crosshairAt is { } at)
        {
            var pen = new Pen(new SolidColorBrush(ActualThemeVariant == ThemeVariant.Dark ? Color.FromArgb(110, 200, 200, 200) : Color.FromArgb(110, 60, 60, 60)), 1);
            context.DrawLine(pen, new Point(0, Math.Round(at.Y) + 0.5), new Point(Bounds.Width, Math.Round(at.Y) + 0.5));
            context.DrawLine(pen, new Point(Math.Round(at.X) + 0.5, 0), new Point(Math.Round(at.X) + 0.5, Bounds.Height));
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        StopZoomAnimation();
        // Frees the cached picture of a hidden tab; an operation still queued with the old cache draws uncached.
        _baseLayer.Dispose();
        _baseLayer = new BaseLayerCache();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsMiddleButtonPressed || (_spaceHeld && point.Properties.IsLeftButtonPressed))
        {
            StopZoomAnimation();
            _panning = true;
            _spacePanned = _spaceHeld;
            _panScreenStart = point.Position;
            _panViewportStart = Viewport;
            ShowCursor();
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
        var point = e.GetCurrentPoint(this);
        var position = point.Position;
        if (ShowCrosshair)
        {
            _crosshairAt = position;
            InvalidateVisual();
        }

        if (_panning)
        {
            SetCurrentValue(ViewportProperty, _panViewportStart.Pan(ToPoint2(_panScreenStart), ToPoint2(position)));
            return;
        }

        // Avalonia reports a button going down while another is held as a move, not a press: the right button during a drag ends it (SE-03).
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            CadPointerPressed?.Invoke(this, new CadPointerEventArgs(ToWorld(position), MouseButton.Right, e.KeyModifiers));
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
            ShowCursor();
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
            ShowCursor();
            return;
        }

        CadPointerCaptureLost?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_crosshairAt is not null)
        {
            _crosshairAt = null;
            InvalidateVisual();
        }

        if (InteractionState is { } state && (state.Hover is not null || state.HoverPin is not null || state.HoverText is not null || state.Snap is not null))
        {
            state.Hover = null;
            state.HoverPin = null;
            state.HoverText = null;
            state.Snap = null;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Escape:
                CadCancelRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                break;
            case Key.Space when e.KeyModifiers == KeyModifiers.None:
                if (!_spaceHeld)
                {
                    _spacePanned = false;
                }

                _spaceHeld = true;
                ShowCursor();
                e.Handled = true;
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down:
                var dx = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
                var dy = e.Key == Key.Down ? -1 : e.Key == Key.Up ? 1 : 0;
                if (ArrowKey?.Invoke(dx, dy, e.KeyModifiers) == true)
                {
                    e.Handled = true;
                }
                else if (e.KeyModifiers == KeyModifiers.None && InteractionState is not { Selected.Count: > 0 })
                {
                    PanByArrow(e.Key);
                    e.Handled = true;
                }

                break;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key == Key.Space)
        {
            var tapped = _spaceHeld && !_spacePanned;
            _spaceHeld = false;
            ShowCursor();
            if (tapped)
            {
                ToolKeyModifiers = e.KeyModifiers;
                SpaceTapped?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        _spaceHeld = false; // its release goes to whatever has the focus now
        ShowCursor();
    }

    private void ShowCursor() => Cursor = _panning || _spaceHeld ? HandCursor.Value : ToolCursor ?? Cursor.Default;

    private void PanByArrow(Key key)
    {
        var dx = ArrowPanFraction * Viewport.ScreenWidth;
        var dy = ArrowPanFraction * Viewport.ScreenHeight;
        var to = key switch
        {
            Key.Left => new Point2(dx, 0),
            Key.Right => new Point2(-dx, 0),
            Key.Up => new Point2(0, dy),
            _ => new Point2(0, -dy),
        };
        SetCurrentValue(ViewportProperty, Viewport.Pan(Point2.Origin, to));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            var delta = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X; // some platforms turn a Shift+wheel into a sideways one
            SetCurrentValue(ViewportProperty, Viewport.Pan(Point2.Origin, new Point2(delta * WheelPanPixels, 0)));
        }
        else if (e.Delta.Y != 0)
        {
            ZoomWheel(ToPoint2(e.GetPosition(this)), Math.Pow(WheelZoomStep, e.Delta.Y));
        }

        e.Handled = true;
    }

    private void ZoomWheel(Point2 pivot, double factor)
    {
        var from = _zoomTimer is { IsEnabled: true } ? _zoomTarget : Viewport.Zoom;
        var target = Math.Clamp(from * factor, Viewport.MinZoom, Viewport.MaxZoom);
        if (!SmoothZoom)
        {
            ApplyZoom(pivot, target);
            return;
        }

        _zoomFrom = Viewport.Zoom;
        _zoomTarget = target;
        _zoomPivot = pivot;
        _zoomStart = Stopwatch.GetTimestamp();
        if (_zoomTimer is null)
        {
            _zoomTimer = new DispatcherTimer { Interval = ZoomFrame };
            _zoomTimer.Tick += (_, _) => OnZoomFrame();
        }

        _zoomTimer.Start();
    }

    private void OnZoomFrame()
    {
        var progress = Math.Min(1, Stopwatch.GetElapsedTime(_zoomStart) / ZoomAnimation);
        ApplyZoom(_zoomPivot, progress < 1 ? _zoomFrom * Math.Pow(_zoomTarget / _zoomFrom, progress) : _zoomTarget);
        if (progress >= 1)
        {
            StopZoomAnimation();
        }
    }

    private void StopZoomAnimation() => _zoomTimer?.Stop();

    private void ApplyZoom(Point2 pivot, double zoom)
    {
        var factor = zoom / Viewport.Zoom;
        if (Math.Abs(factor - 1.0) > 1e-9)
        {
            _applyingZoom = true;
            SetCurrentValue(ViewportProperty, Viewport.ZoomAt(pivot, factor));
            _applyingZoom = false;
        }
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

            OnBoundsChanged(); // this state may not know the size yet, and the bounds will not change again to tell it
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
        if (!_applyingZoom)
        {
            StopZoomAnimation(); // a fit or a pan took over
        }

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
        ViewportSized?.Invoke(this, EventArgs.Empty);
    }

    private Point2 ToWorld(Point screenPoint) => Viewport.ScreenToWorld(ToPoint2(screenPoint));

    private static Point2 ToPoint2(Point p) => new(p.X, p.Y);
}
