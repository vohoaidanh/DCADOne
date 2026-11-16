// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using SkiaSharp;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>SY-03, SY-04, SY-05: pins show whether they are free, are easy to hit, and texts stay upright.</summary>
public sealed class PinDrawingTests
{
    private static readonly EntityRef Owner = EntityRef.Of(Sym(1));

    private static ProjectDocument TwoLamps() => Empty()
        .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
        .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
        .Run(new AddSheet(NewSheet(1, 1)))
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }));

    private static PinMarkerRenderItem Pin(Point2 position, bool connected = false, bool drawnHere = true) =>
        new() { Owner = Owner, Bounds = new Rect2(position.X, position.Y, position.X, position.Y), Pin = new("P", "1"), Position = position, Connected = connected, DrawnHere = connected && drawnHere };

    private static SKBitmap Draw(Scene scene, Viewport viewport, InteractionFrame? frame = null)
    {
        var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        Renderer.DrawBase(canvas, viewport, scene);
        if (frame is not null)
        {
            Renderer.DrawInteraction(canvas, viewport, frame, scene: scene);
        }

        return bitmap;
    }

    private static int Inked(SKBitmap bitmap) => bitmap.Pixels.Count(p => p != SKColors.White);

    private static Viewport View => new(new Point2(0, 0), 10, 100, 100);

    [Fact]
    public void Scene_MarksAPinWithAWireAsConnected()
    {
        var document = TwoLamps().Run(new AddWire(NewWire(1, "1", new PinRef(D(1), "X1", "1"), new PinRef(D(2), "X1", "1"))));

        var pins = SceneBuilder.Build(document.Sheets[S(1)], document, TestParts.Catalog).Items.OfType<PinMarkerRenderItem>().ToList();

        Assert.Equal(2, pins.Count(p => p.Connected));
        Assert.Equal(2, pins.Count(p => !p.Connected));
    }

    [Fact]
    public void AFreePin_DrawsAMarker_AndAConnectedPinDoesNot()
    {
        using var free = Draw(new Scene([Pin(new Point2(0, 0))]), View);
        using var connected = Draw(new Scene([Pin(new Point2(0, 0), connected: true)]), View);

        Assert.True(Inked(free) > 0);
        Assert.Equal(0, Inked(connected));
    }

    [Fact]
    public void AConnectedPin_WhoseWireIsNotDrawnOnThisPage_GetsAGreyRing()
    {
        using var notDrawn = Draw(new Scene([Pin(new Point2(0, 0), connected: true, drawnHere: false)]), View);

        Assert.True(Inked(notDrawn) > 0); // DP-G3
    }

    [Fact]
    public void AHoveredPin_GetsARing_EvenWhenConnected()
    {
        var scene = new Scene([Pin(new Point2(0, 0), connected: true)]);
        using var bitmap = Draw(scene, View, InteractionFrame.Empty with { HoverPin = new Point2(0, 0) });

        Assert.True(Inked(bitmap) > 0);
    }

    [Fact]
    public void TheHoverRing_KeepsItsMinimumSizeWhenZoomedOut()
    {
        var scene = new Scene([Pin(new Point2(0, 0), connected: true)]);
        using var bitmap = Draw(scene, new Viewport(new Point2(0, 0), 0.5, 100, 100), InteractionFrame.Empty with { HoverPin = new Point2(0, 0) });

        Assert.True(Inked(bitmap) > 4);
    }

    [Fact]
    public void TheWireTool_DrawsFreePinsStronger()
    {
        var scene = new Scene([Pin(new Point2(0, 0))]);
        using var normal = Draw(scene, View);
        using var strong = Draw(scene, View, InteractionFrame.Empty with { EmphasizeFreePins = true });

        Assert.True(Inked(strong) > Inked(normal));
    }

    [Fact]
    public void TheWireTool_IsStillStronger_WhereTheLineIsAtItsMinimumWidth()
    {
        var view = new Viewport(new Point2(0, 0), 2, 100, 100);
        var scene = new Scene([Pin(new Point2(0, 0))]);
        using var normal = Draw(scene, view);
        using var strong = Draw(scene, view, InteractionFrame.Empty with { EmphasizeFreePins = true });

        Assert.True(Inked(strong) > Inked(normal));
    }

    [Fact]
    public void TheWireTool_DrawsNoPins_WherePinMarkersAreHidden()
    {
        var view = new Viewport(new Point2(0, 0), RenderOptions.Default.MinPinMarkerZoom / 2, 100, 100);
        using var bitmap = Draw(new Scene([Pin(new Point2(0, 0))]), view, InteractionFrame.Empty with { EmphasizeFreePins = true });

        Assert.Equal(0, Inked(bitmap));
    }

    [Fact]
    public void AThinBody_DoesNotTakeAClickFromAWireUnderThePointer()
    {
        var thin = new SymbolRefRenderItem
        {
            Owner = Owner,
            Bounds = new Rect2(0, 0, 0, 10),
            Symbol = new SymbolDef { Id = "contact" },
            Position = new Point2(0, 0),
            Rotation = Rotation.R0,
            Mirrored = false,
        };
        var wire = new WireRenderItem
        {
            Owner = EntityRef.Of(W(1)),
            Bounds = new Rect2(1.2, 2, 20, 8),
            Points = [new Point2(1.2, 2), new Point2(1.2, 8), new Point2(20, 8)],
        };

        Assert.Same(wire, SelectTool.HitTest(new Scene([thin, wire]), new Point2(1.2, 5), zoom: 100));
    }

    [Fact]
    public void AThinBody_IsHitAcrossThreeMillimetres()
    {
        var thin = new SymbolRefRenderItem
        {
            Owner = Owner,
            Bounds = new Rect2(0, 0, 0, 10),
            Symbol = new SymbolDef { Id = "contact" },
            Position = new Point2(0, 0),
            Rotation = Rotation.R0,
            Mirrored = false,
        };
        var scene = new Scene([thin]);

        Assert.NotNull(SelectTool.HitTest(scene, new Point2(1.4, 5), zoom: 100));
        Assert.Null(SelectTool.HitTest(scene, new Point2(3, 5), zoom: 100));
    }

    [Theory]
    [InlineData(Rotation.R0, false)]
    [InlineData(Rotation.R90, false)]
    [InlineData(Rotation.R180, false)]
    [InlineData(Rotation.R270, false)]
    [InlineData(Rotation.R0, true)]
    [InlineData(Rotation.R90, true)]
    [InlineData(Rotation.R180, true)]
    [InlineData(Rotation.R270, true)]
    public void EveryOrientation_DrawsAnUprightText(Rotation rotation, bool mirrored)
    {
        var text = new TextPrimitive(new Point2(1, 0), "K1", 2);
        var item = new SymbolRefRenderItem
        {
            Owner = Owner,
            Bounds = new Rect2(-20, -20, 20, 20),
            Symbol = new SymbolDef { Id = "s", Graphics = [text] },
            Position = new Point2(0, 0),
            Rotation = rotation,
            Mirrored = mirrored,
        };

        using var bitmap = Draw(new Scene([item]), new Viewport(new Point2(0, 0), 5, 100, 100));
        var inked = Enumerable.Range(0, bitmap.Height).SelectMany(y => Enumerable.Range(0, bitmap.Width).Where(x => bitmap.GetPixel(x, y) != SKColors.White).Select(x => (x, y))).ToList();

        // Text height is along the screen's vertical at every orientation: "K1" at 3 mm is wider than it is tall.
        Assert.NotEmpty(inked);
        Assert.True(inked.Max(p => p.x) - inked.Min(p => p.x) > inked.Max(p => p.y) - inked.Min(p => p.y));
    }
}
