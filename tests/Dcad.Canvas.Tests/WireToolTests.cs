// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T7: WireTool (pin→vertices→pin / off-sheet).</summary>
public sealed class WireToolTests
{
    private static (ProjectDocument Doc, Sheet Sheet, Scene Scene) TwoLampsOnASheet()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }));
        var sheet = doc.Sheets[S(1)];
        return (doc, sheet, SceneBuilder.Build(sheet, doc, TestParts.Catalog));
    }

    private static ToolContext NewContext(ProjectDocument doc, Sheet sheet, Scene scene, double zoom = 1) => new()
    {
        Document = doc,
        SheetId = sheet.Id,
        Scene = scene,
        State = new InteractionState(new Viewport(Point2.Origin, zoom, 800, 600)),
    };

    private static Wire MakeWire(PinRef a, PinRef b) => NewWire(1, "1", a, b);

    /// <summary>The single command a finished wire emits: one Transaction of AddWire + AddWireGraphic.</summary>
    private static (AddWire AddWire, AddWireGraphic AddGraphic) Unpack(ToolContext context)
    {
        var transaction = Assert.IsType<Transaction>(Assert.Single(context.Commands));
        Assert.Equal(2, transaction.Commands.Count);
        return (Assert.IsType<AddWire>(transaction.Commands[0]), Assert.IsType<AddWireGraphic>(transaction.Commands[1]));
    }

    [Fact]
    public void ClickPinThenPin_EmitsOneTransactionOfAddWireThenAddWireGraphic_WithNoVertices()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5)); // pin X1.1 of symbol 1 (left edge)
        tool.PointerDown(context, new Point2(100, 5)); // pin X1.1 of symbol 2 (left edge)

        var (addWire, addGraphic) = Unpack(context);
        Assert.Equal(D(1), addWire.Wire.A.Device);
        Assert.Equal(D(2), addWire.Wire.B.Device);
        Assert.Equal(addWire.Wire.Id, addGraphic.Graphic.WireId);
        Assert.Equal(sheet.Id, addGraphic.SheetId);
        Assert.Empty(addGraphic.Graphic.Vertices);
        Assert.IsType<PinGraphicAnchor>(addGraphic.Graphic.Start);
        Assert.IsType<PinGraphicAnchor>(addGraphic.Graphic.End);
        Assert.False(tool.IsRouting);
    }

    [Fact]
    public void ClickPin_ThenEmptyPoint_ThenPin_AddsAVertex()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5));
        tool.PointerDown(context, new Point2(50, 30));
        tool.PointerDown(context, new Point2(100, 5));

        // Every leg is horizontal or vertical (docs/07-ui-ux.md section 5): (0,5) -> (50,5) corner ->
        // (50,30) clicked vertex -> (100,30) corner -> (100,5) end pin.
        var (_, addGraphic) = Unpack(context);
        Assert.Equal([new Point2(50, 5), new Point2(50, 30), new Point2(100, 30)], addGraphic.Graphic.Vertices);
    }

    [Fact]
    public void AStraightRunBetweenAlignedPins_NeedsNoCorner()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5));
        tool.PointerDown(context, new Point2(100, 5));

        Assert.Empty(Unpack(context).AddGraphic.Graphic.Vertices);
    }

    [Fact]
    public void WithOrtho_AClickedVertexIsPulledOntoTheRowOfThePreviousPoint()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1)) { Ortho = true };

        tool.PointerDown(context, new Point2(0, 5));
        tool.PointerDown(context, new Point2(50, 8)); // mostly horizontal: lands on y = 5
        tool.PointerDown(context, new Point2(100, 5));

        Assert.Equal([new Point2(50, 5)], Unpack(context).AddGraphic.Graphic.Vertices);
    }

    [Fact]
    public void Preview_StartsAtThePin_AndShowsTheCornerToTheCursor()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5));
        tool.PointerMove(context, new Point2(40, 30));

        Assert.Equal([new Point2(0, 5), new Point2(40, 5), new Point2(40, 30)], context.State.ToolPreview);
    }

    [Fact]
    public void ClickNearAPin_WithinHitTestRadius_StartsRouting()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0.3, 5.3)); // close to pin (0, 5), not exact

        Assert.True(tool.IsRouting);
    }

    [Fact]
    public void ClickSameStartPinAgain_DoesNotFinishAsASelfLoop()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5));
        tool.PointerDown(context, new Point2(0, 5)); // same pin again

        Assert.Empty(context.Commands);
        Assert.True(tool.IsRouting);
    }

    [Fact]
    public void PointerDown_NotOnAPin_WhileIdle_DoesNothing()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(50, 30));

        Assert.Empty(context.Commands);
        Assert.False(tool.IsRouting);
    }

    [Fact]
    public void FinishOffSheet_EmitsAnOffSheetEndAnchor()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));
        var otherEnd = Pin(2, "X1", "1");

        tool.PointerDown(context, new Point2(0, 5));
        tool.FinishOffSheet(context, otherEnd, new Point2(200, 5), Direction.Right);

        var (addWire, addGraphic) = Unpack(context);
        Assert.Equal(otherEnd, addWire.Wire.B);
        var end = Assert.IsType<OffSheetAnchor>(addGraphic.Graphic.End);
        Assert.Equal(new Point2(200, 5), end.Position);
        Assert.Equal(Direction.Right, end.Direction);
    }

    [Fact]
    public void Cancel_AbortsTheInProgressWire_WithoutEmittingCommands()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5));
        tool.Cancel(context);
        tool.PointerDown(context, new Point2(50, 30)); // empty space: idle after cancel, so this is a no-op, not a finish

        Assert.False(tool.IsRouting);

        Assert.Empty(context.Commands);
        Assert.Null(context.State.ToolPreview);
    }

    [Fact]
    public void DrawingAWire_IsASingleUndoStep()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));
        tool.PointerDown(context, new Point2(0, 5));
        tool.PointerDown(context, new Point2(100, 5));
        var store = new DocumentStore(doc, Context);

        var result = store.Execute(Assert.Single(context.Commands));
        Assert.True(result.Succeeded, result.ToString());
        Assert.Single(store.Current.Wires);
        Assert.Single(store.Current.Sheets[S(1)].WireGraphics);

        store.Undo();

        Assert.Equal(doc, store.Current);
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void AtLowZoom_AClickAFewMillimetresFromAPin_StillHitsIt()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene, zoom: 1); // 8 px tolerance = 8 mm
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(3, 5)); // 3 mm right of pin X1.1 (0, 5)
        tool.PointerDown(context, new Point2(100, 5));

        Assert.Equal(Pin(1, "X1", "1"), Unpack(context).AddWire.Wire.A);
    }

    [Fact]
    public void AtHighZoom_TheSameDistanceIsAMiss()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene, zoom: 10); // 8 px tolerance = 0.8 mm

        var tool = new WireTool(MakeWire, () => Gr(1));
        tool.PointerDown(context, new Point2(3, 5));

        Assert.False(tool.IsRouting);
    }

    [Fact]
    public void AClickWithinReachOfTwoPins_PicksTheNearest()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var pins = scene.Items.OfType<PinMarkerRenderItem>().Where(p => p.Owner.Id == Sym(1).Value).Take(2).ToList();
        Assert.Equal(2, pins.Count);
        var (a, b) = (pins[0], pins[1]);
        var closerToB = new Point2(a.Position.X + 0.7 * (b.Position.X - a.Position.X), a.Position.Y + 0.7 * (b.Position.Y - a.Position.Y));
        var context = NewContext(doc, sheet, scene, zoom: 0.1); // 80 mm tolerance: both pins in reach
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, closerToB);
        tool.PointerDown(context, new Point2(100, 5));

        Assert.Equal(b.Pin, Unpack(context).AddWire.Wire.A.Local);
    }
}
