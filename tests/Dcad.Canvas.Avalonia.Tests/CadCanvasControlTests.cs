// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Avalonia.Tests;

/// <summary>M5-T1: Canvas host (docs/10-implementation-plan.md).</summary>
public sealed class CadCanvasControlTests
{
    private static Scene OneLineScene() =>
        new([new WireRenderItem
        {
            Owner = new EntityRef(EntityKind.Wire, Guid.NewGuid()),
            Bounds = new Rect2(0, 0, 100, 100),
            Points = ValueList.From([new Point2(0, 0), new Point2(100, 100)]),
        }]);

    [AvaloniaFact]
    public void Render_WithAScene_ProducesANonEmptyFrame()
    {
        var control = new CadCanvasControl
        {
            Width = 200,
            Height = 200,
            Scene = OneLineScene(),
            Viewport = new Viewport(new Point2(50, 50), 1, 200, 200),
        };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();

        var frame = window.CaptureRenderedFrame();

        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);

        Assert.True(HasNonWhitePixel(bitmap), "Expected the rendered frame to contain the drawn line, not just the white background.");
    }

    [AvaloniaFact]
    public void ARelease_ComesBeforeTheCaptureIsLost_SoADragStillLands()
    {
        var control = new CadCanvasControl
        {
            Width = 200,
            Height = 200,
            Viewport = new Viewport(new Point2(50, 50), 1, 200, 200),
        };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        var events = new List<string>();
        control.CadPointerReleased += (_, _) => events.Add("released");
        control.CadPointerCaptureLost += (_, _) => events.Add("lost");

        window.MouseDown(new Point(60, 40), MouseButton.Left, RawInputModifiers.None);
        window.MouseMove(new Point(90, 70), RawInputModifiers.LeftMouseButton);
        Assert.Empty(events);
        window.MouseUp(new Point(90, 70), MouseButton.Left, RawInputModifiers.None);

        Assert.Equal(["released", "lost"], events);
    }

    /// <summary>Avalonia reports a button going down while another is held as a move, not a press (SE-03: the right button ends a drag).</summary>
    [AvaloniaFact]
    public void TheRightButton_DuringALeftDrag_IsStillAPress()
    {
        var (control, window) = ShownCanvas();
        var pressed = new List<MouseButton>();
        control.CadPointerPressed += (_, e) => pressed.Add(e.ChangedButton);
        try
        {
            window.MouseDown(new Point(60, 40), MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(new Point(90, 70), RawInputModifiers.LeftMouseButton);
            window.MouseDown(new Point(90, 70), MouseButton.Right, RawInputModifiers.LeftMouseButton | RawInputModifiers.RightMouseButton);

            Assert.Equal([MouseButton.Left, MouseButton.Right], pressed);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MouseClick_NotMiddleButton_RaisesCadPointerPressedInWorldCoordinates()
    {
        var control = new CadCanvasControl
        {
            Width = 200,
            Height = 200,
            Viewport = new Viewport(new Point2(50, 50), 1, 200, 200),
        };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        CadPointerEventArgs? received = null;
        control.CadPointerPressed += (_, e) => received = e;

        window.MouseDown(new Point(60, 40), MouseButton.Left, RawInputModifiers.None);

        Assert.NotNull(received);
        var expected = control.Viewport.ScreenToWorld(new Point2(60, 40));
        Assert.Equal(expected.X, received!.WorldPoint.X, 1e-6);
        Assert.Equal(expected.Y, received.WorldPoint.Y, 1e-6);
    }

    [AvaloniaFact]
    public void MiddleButtonDrag_PansTheViewport_WithoutRaisingCadPointerEvents()
    {
        var control = new CadCanvasControl
        {
            Width = 200,
            Height = 200,
            Viewport = new Viewport(new Point2(50, 50), 1, 200, 200),
        };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        var raised = false;
        control.CadPointerPressed += (_, _) => raised = true;
        control.CadPointerMoved += (_, _) => raised = true;
        var expectedViewport = control.Viewport.Pan(new Point2(100, 100), new Point2(120, 90));

        window.MouseDown(new Point(100, 100), MouseButton.Middle, RawInputModifiers.None);
        window.MouseMove(new Point(120, 90), RawInputModifiers.MiddleMouseButton);
        window.MouseUp(new Point(120, 90), MouseButton.Middle, RawInputModifiers.None);

        Assert.False(raised, "Panning should not be forwarded as tool pointer input.");
        Assert.Equal(expectedViewport.Center.X, control.Viewport.Center.X, 1e-6);
        Assert.Equal(expectedViewport.Center.Y, control.Viewport.Center.Y, 1e-6);
    }

    [AvaloniaFact]
    public void MouseWheel_ZoomsAtTheCursor_KeepingTheWorldPointUnderItFixed()
    {
        var control = new CadCanvasControl
        {
            Width = 200,
            Height = 200,
            Viewport = new Viewport(new Point2(50, 50), 1, 200, 200),
        };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        var cursor = new Point(150, 50);
        var worldUnderCursorBefore = control.Viewport.ScreenToWorld(new Point2(cursor.X, cursor.Y));

        window.MouseWheel(cursor, new Vector(0, 1), RawInputModifiers.None);

        Assert.True(control.Viewport.Zoom > 1, "Scrolling up should zoom in.");
        var worldUnderCursorAfter = control.Viewport.ScreenToWorld(new Point2(cursor.X, cursor.Y));
        Assert.Equal(worldUnderCursorBefore.X, worldUnderCursorAfter.X, 1e-6);
        Assert.Equal(worldUnderCursorBefore.Y, worldUnderCursorAfter.Y, 1e-6);
    }

    [AvaloniaFact]
    public void Resizing_UpdatesTheViewportScreenSize()
    {
        var control = new CadCanvasControl { Width = 200, Height = 150, Viewport = new Viewport(Point2.Origin, 1, 1, 1) };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();

        Assert.Equal(200, control.Viewport.ScreenWidth, 1e-6);
        Assert.Equal(150, control.Viewport.ScreenHeight, 1e-6);
    }

    [AvaloniaFact]
    public void PanningTheCanvas_UpdatesInteractionStateViewport()
    {
        var control = new CadCanvasControl { Width = 200, Height = 200, Viewport = new Viewport(new Point2(50, 50), 1, 200, 200) };
        var state = new InteractionState(control.Viewport);
        control.InteractionState = state;
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();

        window.MouseDown(new Point(100, 100), MouseButton.Middle, RawInputModifiers.None);
        window.MouseMove(new Point(120, 90), RawInputModifiers.MiddleMouseButton);
        window.MouseUp(new Point(120, 90), MouseButton.Middle, RawInputModifiers.None);

        Assert.Equal(control.Viewport.Center.X, state.Viewport.Center.X, 1e-6);
        Assert.Equal(control.Viewport.Center.Y, state.Viewport.Center.Y, 1e-6);
    }

    [AvaloniaFact]
    public void SettingInteractionStateViewport_MovesTheCanvas()
    {
        var control = new CadCanvasControl { Width = 200, Height = 200, Viewport = new Viewport(Point2.Origin, 1, 200, 200) };
        var state = new InteractionState(control.Viewport);
        control.InteractionState = state;
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        var newViewport = new Viewport(new Point2(500, 500), 2, 200, 200);

        state.Viewport = newViewport;

        Assert.Equal(newViewport.Center.X, control.Viewport.Center.X, 1e-6);
        Assert.Equal(newViewport.Zoom, control.Viewport.Zoom, 1e-6);
    }

    [AvaloniaFact]
    public void EscapeKey_RaisesCadCancelRequested()
    {
        var control = new CadCanvasControl { Width = 200, Height = 200, Viewport = new Viewport(Point2.Origin, 1, 200, 200) };
        var window = new Window { Content = control, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        control.Focus();
        var raised = false;
        control.CadCancelRequested += (_, _) => raised = true;

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

        Assert.True(raised);
    }

    [AvaloniaFact]
    public void PointerExitingTheControl_ClearsHoverAndSnap()
    {
        var control = new CadCanvasControl { Width = 200, Height = 200, Viewport = new Viewport(Point2.Origin, 1, 200, 200) };
        var state = new InteractionState(control.Viewport)
        {
            Hover = new EntityRef(EntityKind.Wire, Guid.NewGuid()),
            Snap = new SnapResult(Point2.Origin, SnapKind.Grid, null),
        };
        control.InteractionState = state;
        // A window larger than the control centers the fixed-size control within it (see the
        // M5-T1 sizing note above): with a 400x400 window and a 200x200 control, the control
        // occupies screen (100,100)-(300,300), leaving (10,10) clearly outside it.
        var window = new Window { Content = control, Width = 400, Height = 400 };
        window.Show();
        window.MouseMove(new Point(200, 200), RawInputModifiers.None);

        window.MouseMove(new Point(10, 10), RawInputModifiers.None);

        Assert.Null(state.Hover);
        Assert.Null(state.Snap);
    }

    private static bool HasNonWhitePixel(SKBitmap bitmap)
    {
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y) != SKColors.White)
                {
                    return true;
                }
            }
        }

        return false;
    }

    [AvaloniaFact]
    public void TheOutsideOfThePaper_FollowsTheTheme()
    {
        var control = new CadCanvasControl { Viewport = new Viewport(Point2.Origin, 1, 300, 200) };
        var window = new Window { Width = 300, Height = 200, Content = control, RequestedThemeVariant = global::Avalonia.Styling.ThemeVariant.Light };
        window.Show();
        try
        {
            AssertOutside(window, DrawingStyle.Light.Outside);

            window.RequestedThemeVariant = global::Avalonia.Styling.ThemeVariant.Dark;

            AssertOutside(window, DrawingStyle.Dark.Outside);
        }
        finally
        {
            window.Close();
        }

        static void AssertOutside(Window shown, SkiaSharp.SKColor expected)
        {
            using var frame = shown.CaptureRenderedFrame();
            Assert.NotNull(frame);
            using var locked = frame!.Lock();
            var rgba = System.Runtime.InteropServices.Marshal.ReadInt32(locked.Address + (50 * locked.RowBytes) + (50 * 4));
            Assert.Equal(expected, new SkiaSharp.SKColor((byte)rgba, (byte)(rgba >> 8), (byte)(rgba >> 16), (byte)(rgba >> 24)));
        }
    }

    private static (CadCanvasControl Control, Window Window) ShownCanvas()
    {
        var control = new CadCanvasControl { Viewport = new Viewport(new Point2(50, 50), 1, 200, 200) };
        var window = new Window { Width = 200, Height = 200, Content = control };
        window.Show();
        control.Focus();
        return (control, window);
    }

    [AvaloniaFact]
    public void TheWheel_ZoomsBy1Point2_WithinTheLimits()
    {
        var (control, window) = ShownCanvas();
        try
        {
            window.MouseWheel(new Point(100, 100), new Vector(0, 1));
            Assert.Equal(1.2, control.Viewport.Zoom, 9);

            for (var i = 0; i < 100; i++)
            {
                window.MouseWheel(new Point(100, 100), new Vector(0, 1));
            }

            Assert.Equal(Viewport.MaxZoom, control.Viewport.Zoom, 9);

            for (var i = 0; i < 100; i++)
            {
                window.MouseWheel(new Point(100, 100), new Vector(0, -1));
            }

            Assert.Equal(Viewport.MinZoom, control.Viewport.Zoom, 9);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ASidewaysWheel_DoesNotZoom()
    {
        var (control, window) = ShownCanvas();
        try
        {
            var before = control.Viewport;

            window.MouseWheel(new Point(100, 100), new Vector(1, 0));

            Assert.Equal(before, control.Viewport);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ShiftWheel_PansSideways_WithoutZooming()
    {
        var (control, window) = ShownCanvas();
        try
        {
            window.MouseWheel(new Point(100, 100), new Vector(0, 1), RawInputModifiers.Shift);

            Assert.Equal(1, control.Viewport.Zoom);
            Assert.Equal(50 - 60, control.Viewport.Center.X, 9);
            Assert.Equal(50, control.Viewport.Center.Y, 9);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ArrowKeys_Pan_OnlyWithNothingSelected()
    {
        var (control, window) = ShownCanvas();
        control.InteractionState = new InteractionState(control.Viewport);
        try
        {
            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            Assert.True(control.Viewport.Center.X > 50);
            var panned = control.Viewport;

            control.InteractionState.Selected.Add(new EntityRef(EntityKind.Wire, Guid.NewGuid()));
            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);

            Assert.Equal(panned, control.Viewport);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SpaceAndLeftDrag_Pans_AndTheToolSeesNothing()
    {
        var (control, window) = ShownCanvas();
        var pressed = 0;
        control.CadPointerPressed += (_, _) => pressed++;
        try
        {
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.MouseDown(new Point(100, 100), MouseButton.Left);
            window.MouseMove(new Point(120, 100));
            window.MouseUp(new Point(120, 100), MouseButton.Left);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

            Assert.Equal(0, pressed);
            Assert.Equal(30, control.Viewport.Center.X, 9);

            window.MouseDown(new Point(100, 100), MouseButton.Left);
            window.MouseUp(new Point(100, 100), MouseButton.Left);

            Assert.Equal(1, pressed); // Space released: a click again
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SmoothZoom_ReachesTheSamePlace_KeepingThePointUnderTheCursor()
    {
        var (control, window) = ShownCanvas();
        control.SmoothZoom = true;
        var cursor = new Point(40, 160);
        var worldBefore = control.Viewport.ScreenToWorld(new Point2(cursor.X, cursor.Y));
        try
        {
            window.MouseWheel(cursor, new Vector(0, 1));
            Assert.Equal(1, control.Viewport.Zoom); // not there yet: the frames are still to come
            using var enough = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
            global::Avalonia.Threading.Dispatcher.UIThread.MainLoop(enough.Token);

            Assert.Equal(1.2, control.Viewport.Zoom, 9);
            var worldAfter = control.Viewport.ScreenToWorld(new Point2(cursor.X, cursor.Y));
            Assert.Equal(worldBefore.X, worldAfter.X, 6);
            Assert.Equal(worldBefore.Y, worldAfter.Y, 6);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ViewportSized_SaysWhenTheRealSizeIsKnown()
    {
        var control = new CadCanvasControl();
        var sized = 0;
        control.ViewportSized += (_, _) => sized++;
        var window = new Window { Width = 300, Height = 200, Content = control };

        window.Show();
        try
        {
            Assert.True(sized > 0);
            Assert.Equal(300, control.Viewport.ScreenWidth);
        }
        finally
        {
            window.Close();
        }
    }
}
