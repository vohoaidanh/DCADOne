// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using SkiaSharp;

namespace Dcad.Canvas.Avalonia.Tests;

/// <summary>M5-T1: Canvas host (docs/10-implementation-plan.md).</summary>
public sealed class CadCanvasControlTests
{
    private static Scene OneLineScene() =>
        new([new WireRenderItem
        {
            Owner = new RenderOwner(RenderOwnerKind.Wire, Guid.NewGuid()),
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
}
