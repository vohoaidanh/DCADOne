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

public sealed class OffSheetWireToolTests
{
    private static (ProjectDocument Doc, Sheet Sheet1, Sheet Sheet2, Scene Scene1, Scene Scene2) TwoSheetsSetup()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(200, 0) }));

        var sheet1 = doc.Sheets[S(1)];
        var sheet2 = doc.Sheets[S(2)];
        return (doc, sheet1, sheet2,
            SceneBuilder.Build(sheet1, doc, TestParts.Catalog),
            SceneBuilder.Build(sheet2, doc, TestParts.Catalog));
    }

    private static ToolContext NewContext(ProjectDocument doc, Sheet sheet, Scene scene, double zoom = 1) => new()
    {
        Document = doc,
        SheetId = sheet.Id,
        Scene = scene,
        State = new InteractionState(new Viewport(Point2.Origin, zoom, 800, 600)),
    };

    [Fact]
    public void FourClicks_CreatesCompleteCrossSheetWire()
    {
        var (doc, sheet1, sheet2, scene1, scene2) = TwoSheetsSetup();
        var ctx1 = NewContext(doc, sheet1, scene1);
        var ctx2 = NewContext(doc, sheet2, scene2);

        var tool = new OffSheetWireTool((a, b) => NewWire(1, "101", a, b), () => Gr(1));

        // 1. Click start pin on Sheet 1
        tool.PointerDown(ctx1, new Point2(0, 0));
        Assert.Equal(OffSheetWireTool.OffSheetStage.PlaceSourceArrow, tool.CurrentStage);
        Assert.True(tool.IsInProgress);

        // Rotate arrow direction
        tool.Rotate(ctx1);

        // 2. Click to place departure arrow at (50, 0)
        tool.PointerDown(ctx1, new Point2(50, 0));
        Assert.Equal(OffSheetWireTool.OffSheetStage.PlaceDestArrow, tool.CurrentStage);
        Assert.Equal(2, tool.SourcePreviews.Count);
        Assert.NotNull(ctx1.State.ToolPreviews);

        // 3. Switch to Sheet 2 and click to place arrival arrow at (150, 0)
        tool.PointerDown(ctx2, new Point2(150, 0));
        Assert.Equal(OffSheetWireTool.OffSheetStage.PickEndPin, tool.CurrentStage);

        // 4. Click destination pin at (200, 0) on Sheet 2
        tool.PointerDown(ctx2, new Point2(200, 0));
        Assert.True(tool.IsComplete);
        Assert.False(tool.IsInProgress);

        // Verify transaction emitted
        var tx = Assert.IsType<Transaction>(Assert.Single(ctx2.Commands));
        Assert.Equal(3, tx.Commands.Count);

        var addWire = Assert.IsType<AddWire>(tx.Commands[0]);
        var addGraphic1 = Assert.IsType<AddWireGraphic>(tx.Commands[1]);
        var addGraphic2 = Assert.IsType<AddWireGraphic>(tx.Commands[2]);

        Assert.Equal(D(1), addWire.Wire.A.Device);
        Assert.Equal(D(2), addWire.Wire.B.Device);
        Assert.Equal(sheet1.Id, addGraphic1.SheetId);
        Assert.Equal(sheet2.Id, addGraphic2.SheetId);
        Assert.Equal(addWire.Wire.Id, addGraphic1.Graphic.WireId);
        Assert.Equal(addWire.Wire.Id, addGraphic2.Graphic.WireId);

        Assert.IsType<PinGraphicAnchor>(addGraphic1.Graphic.Start);
        Assert.IsType<OffSheetAnchor>(addGraphic1.Graphic.End);

        Assert.IsType<OffSheetAnchor>(addGraphic2.Graphic.Start);
        Assert.IsType<PinGraphicAnchor>(addGraphic2.Graphic.End);
    }

    [Fact]
    public void FourClicks_OnSameSheet_CreatesBrokenWireSuccessfully()
    {
        var (doc, sheet1, _, scene1, _) = TwoSheetsSetup();
        var ctx = NewContext(doc, sheet1, scene1);

        var tool = new OffSheetWireTool((a, b) => NewWire(1, "102", a, b), () => Gr(1));

        // 1. Click start pin
        tool.PointerDown(ctx, new Point2(0, 0));
        Assert.Equal(OffSheetWireTool.OffSheetStage.PlaceSourceArrow, tool.CurrentStage);

        // 2. Place departure arrow
        tool.PointerDown(ctx, new Point2(40, 20));
        Assert.Equal(OffSheetWireTool.OffSheetStage.PlaceDestArrow, tool.CurrentStage);

        // 3. Place arrival arrow on same sheet
        tool.PointerDown(ctx, new Point2(80, 20));
        Assert.Equal(OffSheetWireTool.OffSheetStage.PickEndPin, tool.CurrentStage);

        // Add a lamp E3 on sheet 1 for connecting
        var e3 = Sym(3);
        var docWithE3 = doc
            .Run(new AddDevice(NewDevice(3, "E3", TestParts.Lamp.Id)))
            .Run(new PlaceSymbol(sheet1.Id, new SymbolInstance { Id = e3, DeviceId = D(3), Position = new Point2(100, 20) }));
        var sheet1WithE3 = docWithE3.Sheets[sheet1.Id];
        var sceneWithE3 = SceneBuilder.Build(sheet1WithE3, docWithE3, TestParts.Catalog);
        var ctxWithE3 = NewContext(docWithE3, sheet1WithE3, sceneWithE3);

        // 4. Click destination pin
        tool.PointerDown(ctxWithE3, new Point2(100, 20));
        Assert.True(tool.IsComplete);

        var tx = Assert.IsType<Transaction>(Assert.Single(ctxWithE3.Commands));
        Assert.Equal(3, tx.Commands.Count);
        Assert.IsType<AddWire>(tx.Commands[0]);
    }
}

