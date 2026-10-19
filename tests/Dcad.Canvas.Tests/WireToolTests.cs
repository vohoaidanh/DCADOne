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

    private static ToolContext NewContext(ProjectDocument doc, Sheet sheet, Scene scene) => new()
    {
        Document = doc,
        SheetId = sheet.Id,
        Scene = scene,
        State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)),
    };

    private static Wire MakeWire(PinRef a, PinRef b) => NewWire(1, "1", a, b);

    [Fact]
    public void ClickPinThenPin_EmitsAddWireThenAddWireGraphic_WithNoVertices()
    {
        var (doc, sheet, scene) = TwoLampsOnASheet();
        var context = NewContext(doc, sheet, scene);
        var tool = new WireTool(MakeWire, () => Gr(1));

        tool.PointerDown(context, new Point2(0, 5)); // pin X1.1 of symbol 1 (left edge)
        tool.PointerDown(context, new Point2(100, 5)); // pin X1.1 of symbol 2 (left edge)

        Assert.Equal(2, context.Commands.Count);
        var addWire = Assert.IsType<AddWire>(context.Commands[0]);
        Assert.Equal(D(1), addWire.Wire.A.Device);
        Assert.Equal(D(2), addWire.Wire.B.Device);
        var addGraphic = Assert.IsType<AddWireGraphic>(context.Commands[1]);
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

        var addGraphic = Assert.IsType<AddWireGraphic>(context.Commands[1]);
        var vertex = Assert.Single(addGraphic.Graphic.Vertices);
        Assert.Equal(new Point2(50, 30), vertex);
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

        var addWire = Assert.IsType<AddWire>(context.Commands[0]);
        Assert.Equal(otherEnd, addWire.Wire.B);
        var addGraphic = Assert.IsType<AddWireGraphic>(context.Commands[1]);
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
}
