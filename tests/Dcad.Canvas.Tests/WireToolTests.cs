// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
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

        tool.PointerDown(context, new Point2(0, 0)); // pin X1.1 of symbol 1 (left edge)
        tool.PointerDown(context, new Point2(100, 0)); // pin X1.1 of symbol 2 (left edge)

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

        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(50, 30));
        tool.PointerDown(context, new Point2(100, 0));

        // Every leg is horizontal or vertical (docs/07-ui-ux.md section 5): (0,0) -> (50,0) corner ->
        // (50,30) clicked vertex -> (100,30) corner -> (100,0) end pin.
        var (_, addGraphic) = Unpack(context);
        Assert.Equal([new Point2(50, 0), new Point2(50, 30), new Point2(100, 30)], addGraphic.Graphic.Vertices);
        Assert.Equal(WireRouting.Manual, addGraphic.Graphic.Routing);
    }

    [Fact]
    public void PinToPin_WithNoViaPoint_IsAuto_ThoughThePinsAreNotAligned()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 40) }));
        var sheet = doc.Sheets[S(1)];
        var context = NewContext(doc, sheet, SceneBuilder.Build(sheet, doc, TestParts.Catalog));
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(100, 40));

        var graphic = Unpack(context).AddGraphic.Graphic;
        Assert.Equal(WireRouting.Auto, graphic.Routing);
        Assert.Empty(graphic.Vertices);
    }

    [Fact]
    public void AnOffSheetEnd_WithNoViaPoint_StoresNoVertices()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 0));
        var pending = tool.BreakOffSheet(context, new Point2(-30, 40), Direction.Left);

        Assert.NotNull(pending);
        Assert.Empty(pending.Vertices);
    }

    [Fact]
    public void AStraightRunBetweenAlignedPins_NeedsNoCorner()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(100, 0));

        Assert.Empty(Unpack(context).AddGraphic.Graphic.Vertices);
    }

    [Fact]
    public void WithOrtho_AClickedVertexIsPulledOntoTheRowOfThePreviousPoint()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1)) { Ortho = true };

        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(50, 8)); // mostly horizontal: lands on y = 0
        tool.PointerDown(context, new Point2(100, 0));

        Assert.Equal([new Point2(50, 0)], Unpack(context).AddGraphic.Graphic.Vertices);
    }

    [Fact]
    public void Preview_IsTheRouteToThePointer_AsIfItWereAPinFacingBack()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool((a, b) => NewWire(1, "1", a, b), () => Gr(1));
        var pin = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(1)));
        var pointer = new Point2(pin.Position.X + 50, pin.Position.Y + 30);

        tool.PointerDown(context, pin.Position);
        tool.PointerMove(context, pointer);

        Assert.Equal(WireRouter.Route(pin.Position, pin.Direction, pointer, WireRouter.Toward(pointer, pin.Position)), context.State.ToolPreview);
    }

    [Fact]
    public void Preview_OverAPin_IsTheWireThatPinWillGet()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool((a, b) => NewWire(1, "1", a, b), () => Gr(1));
        var from = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(1)));
        var to = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(2)));

        tool.PointerDown(context, from.Position);
        tool.PointerMove(context, new Point2(to.Position.X + 1, to.Position.Y));

        Assert.Equal(WireRouter.Route(from.Position, from.Direction, to.Position, to.Direction), context.State.ToolPreview);
    }

    [Fact]
    public void AViaPoint_MakesTheWireManual_AndBackspaceTakesItBack()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool((a, b) => NewWire(1, "1", a, b), () => Gr(1));
        var from = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(1)));
        var to = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(2)));

        tool.PointerDown(context, from.Position);
        Assert.False(tool.RemoveLastVia(context));
        tool.PointerDown(context, new Point2(50, 40));
        tool.PointerDown(context, new Point2(60, 60));
        Assert.True(tool.RemoveLastVia(context));
        tool.PointerDown(context, to.Position);

        var graphic = Assert.IsType<Transaction>(Assert.Single(context.Commands)).Commands.OfType<AddWireGraphic>().Single().Graphic;
        Assert.Equal(WireRouting.Manual, graphic.Routing);
        Assert.Contains(new Point2(50, 40), graphic.Vertices);
        Assert.DoesNotContain(new Point2(60, 60), graphic.Vertices);
    }

    [Fact]
    public void AFlip_LeavesTheStepsAlreadyClicked()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool((a, b) => NewWire(1, "1", a, b), () => Gr(1));
        var from = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(1)));
        var to = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(2)));

        tool.PointerDown(context, from.Position);
        tool.PointerDown(context, new Point2(from.Position.X + 50, from.Position.Y + 40));
        tool.FlipFirstBend(context);
        tool.PointerDown(context, to.Position);

        var graphic = Assert.IsType<Transaction>(Assert.Single(context.Commands)).Commands.OfType<AddWireGraphic>().Single().Graphic;
        Assert.Equal(new Point2(from.Position.X + 50, from.Position.Y), graphic.Vertices[0]);
    }

    [Theory]
    [InlineData(true, 50, 0)]
    [InlineData(false, 0, 40)]
    public void TheFirstBend_ChoosesTheCornerOfAStep(bool horizontalFirst, double cornerX, double cornerY)
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool((a, b) => NewWire(1, "1", a, b), () => Gr(1)) { HorizontalFirst = horizontalFirst };
        var from = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(1)));
        var to = scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == EntityRef.Of(Sym(2)));

        tool.PointerDown(context, from.Position);
        tool.PointerDown(context, new Point2(from.Position.X + 50, from.Position.Y + 40));
        tool.PointerDown(context, to.Position);

        var graphic = Assert.IsType<Transaction>(Assert.Single(context.Commands)).Commands.OfType<AddWireGraphic>().Single().Graphic;
        Assert.Equal(new Point2(from.Position.X + cornerX, from.Position.Y + cornerY), graphic.Vertices[0]);
    }

    [Fact]
    public void ClickNearAPin_WithinHitTestRadius_StartsRouting()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0.3, 0.3)); // close to pin (0, 0), not exact

        Assert.True(tool.IsRouting);
    }

    [Fact]
    public void ClickSameStartPinAgain_DoesNotFinishAsASelfLoop()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(0, 0)); // same pin again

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

        tool.PointerDown(context, new Point2(0, 0));
        tool.FinishOffSheet(context, otherEnd, new Point2(200, 0), Direction.Right);

        var (addWire, addGraphic) = Unpack(context);
        Assert.Equal(otherEnd, addWire.Wire.B);
        var end = Assert.IsType<OffSheetAnchor>(addGraphic.Graphic.End);
        Assert.Equal(new Point2(200, 0), end.Position);
        Assert.Equal(Direction.Right, end.Direction);
    }

    [Fact]
    public void Cancel_AbortsTheInProgressWire_WithoutEmittingCommands()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 0));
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
        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(100, 0));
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

        tool.PointerDown(context, new Point2(3, 0)); // 3 mm right of pin X1.1 (0, 0)
        tool.PointerDown(context, new Point2(100, 0));

        Assert.Equal(Pin(1, "X1", "1"), Unpack(context).AddWire.Wire.A);
    }

    [Fact]
    public void AtHighZoom_TheSameDistanceIsAMiss()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene, zoom: 10); // 8 px tolerance = 0.8 mm

        var tool = new WireTool(MakeWire, () => Gr(1));
        tool.PointerDown(context, new Point2(3, 0));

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
        tool.PointerDown(context, new Point2(100, 0));

        Assert.Equal(b.Pin, Unpack(context).AddWire.Wire.A.Local);
    }

    [Fact]
    public void BreakOffSheet_ThenContinueOnAnotherSheet_EmitsTheWireAndBothDrawings_AsOneTransaction()
    {
        // E1 on sheet 1, E2 on sheet 2.
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }));
        var sheet1 = NewContext(doc, doc.Sheets[S(1)], SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog));
        var wireTool = new WireTool(MakeWire, () => Gr(1));
        wireTool.PointerDown(sheet1, new Point2(0, 0));
        wireTool.PointerDown(sheet1, new Point2(-30, 0));

        var pending = wireTool.BreakOffSheet(sheet1, new Point2(-30, 40), Direction.Left);

        Assert.NotNull(pending);
        Assert.Empty(sheet1.Commands); // nothing committed while pending
        Assert.False(wireTool.IsRouting);
        Assert.Equal(new PinRef(D(1), "X1", "1"), pending.StartPin);
        Assert.Equal(new Point2(-30, 0), pending.Vertices[^1]);
        Assert.Null(wireTool.BreakOffSheet(sheet1, Point2.Origin, Direction.Left)); // nothing in progress any more

        var ids = new Queue<WireGraphicId>([Gr(1), Gr(2)]);
        var sheet2 = NewContext(doc, doc.Sheets[S(2)], SceneBuilder.Build(doc.Sheets[S(2)], doc, TestParts.Catalog));
        var continueTool = new ContinueOffSheetWireTool(pending, MakeWire, ids.Dequeue);
        continueTool.PointerDown(sheet2, new Point2(100, 0)); // E2.X1.1

        Assert.True(continueTool.IsComplete);
        var transaction = Assert.IsType<Transaction>(Assert.Single(sheet2.Commands));
        var wire = Assert.IsType<AddWire>(transaction.Commands[0]).Wire;
        Assert.Equal((new PinRef(D(1), "X1", "1"), new PinRef(D(2), "X1", "1")), (wire.A, wire.B));
        var first = Assert.IsType<AddWireGraphic>(transaction.Commands[1]);
        var second = Assert.IsType<AddWireGraphic>(transaction.Commands[2]);
        Assert.Equal((S(1), S(2)), (first.SheetId, second.SheetId));
        Assert.Equal(pending.Break, first.Graphic.End);
        var arrow = Assert.IsType<OffSheetAnchor>(second.Graphic.Start);
        Assert.Equal((new Point2(100 - ContinueOffSheetWireTool.DefaultArrowOffsetMm, 0), Direction.Left), (arrow.Position, arrow.Direction));

        // The transaction applies cleanly: one wire, drawn on both sheets.
        var after = doc.Run(transaction);
        Assert.Single(after.Wires);
        Assert.Single(after.Sheets[S(1)].WireGraphics);
        Assert.Single(after.Sheets[S(2)].WireGraphics);
    }

    [Fact]
    public void ContinueOffSheet_AClickOnEmptySpaceFirst_PlacesTheArrowThere_AndTheStartSheetIsRefused()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var pending = new PendingOffSheetWire(S(9), new PinRef(D(1), "X1", "1"), new PinGraphicAnchor(Sym(1), new("X1", "1")), [], new OffSheetAnchor(new Point2(300, 0), Direction.Right));
        var context = NewContext(doc, sheet, scene);
        var tool = new ContinueOffSheetWireTool(pending, MakeWire, () => Gr(5));

        tool.PointerDown(context, new Point2(150, 40)); // empty: the arrow goes here
        tool.PointerDown(context, new Point2(100, 0));  // E2.X1.1

        var transaction = Assert.IsType<Transaction>(Assert.Single(context.Commands));
        var here = Assert.IsType<AddWireGraphic>(transaction.Commands[2]).Graphic;
        Assert.Equal(new OffSheetAnchor(new Point2(150, 40), Direction.Right), here.Start);
        Assert.Equal(WireRouting.Auto, here.Routing);
        Assert.Empty(here.Vertices);

        var onStartSheet = new ContinueOffSheetWireTool(pending with { Sheet = S(1) }, MakeWire, () => Gr(6));
        var startContext = NewContext(doc, sheet, scene);
        onStartSheet.PointerDown(startContext, new Point2(100, 0));
        Assert.Empty(startContext.Commands);
    }
}
