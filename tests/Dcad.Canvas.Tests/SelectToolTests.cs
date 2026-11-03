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

/// <summary>M4-T7: SelectTool (click, window, crossing).</summary>
public sealed class SelectToolTests
{
    private static ToolContext NewContext(Dcad.Core.Model.ProjectDocument doc, Dcad.Core.Model.Sheet sheet, Scene scene) => new()
    {
        Document = doc,
        SheetId = sheet.Id,
        Scene = scene,
        State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)),
    };

    private static (Dcad.Core.Model.ProjectDocument Doc, Dcad.Core.Model.Sheet Sheet, Scene Scene) TwoSymbols()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new Dcad.Core.Model.SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new Dcad.Core.Model.SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }));
        var sheet = doc.Sheets[S(1)];
        return (doc, sheet, SceneBuilder.Build(sheet, doc, TestParts.Catalog));
    }

    [Fact]
    public void Click_OnASymbol_SelectsIt()
    {
        var (doc, sheet, scene) = TwoSymbols();
        var context = NewContext(doc, sheet, scene);
        var tool = new SelectTool();

        tool.PointerDown(context, new Point2(5, 5));
        tool.PointerUp(context, new Point2(5, 5));

        Assert.Equal(EntityRef.Of(Sym(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void Click_OnEmptySpace_ClearsSelection()
    {
        var (doc, sheet, scene) = TwoSymbols();
        var context = NewContext(doc, sheet, scene);
        context.State.ReplaceSelection([EntityRef.Of(Sym(1))]);
        var tool = new SelectTool();

        tool.PointerDown(context, new Point2(500, 500));
        tool.PointerUp(context, new Point2(500, 500));

        Assert.Empty(context.State.Selected);
    }

    [Fact]
    public void DragLeftToRight_Window_SelectsOnlyFullyEnclosedItems()
    {
        var (doc, sheet, scene) = TwoSymbols();
        var context = NewContext(doc, sheet, scene);
        var tool = new SelectTool();

        // Fully encloses symbol 1 (box 0..20,0..10); only reaches into the left half of symbol 2
        // (box 100..120,0..10), so symbol 2 is not fully enclosed and must be excluded.
        tool.PointerDown(context, new Point2(-5, -10));
        tool.PointerUp(context, new Point2(110, 10));

        Assert.Equal(EntityRef.Of(Sym(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void DragRightToLeft_Crossing_SelectsAnythingTouched()
    {
        var (doc, sheet, scene) = TwoSymbols();
        var context = NewContext(doc, sheet, scene);
        var tool = new SelectTool();

        // The window test's region, dragged right to left from clear paper: crossing mode selects
        // symbol 2 too, since the box only needs to touch it, not fully enclose it.
        tool.PointerDown(context, new Point2(110, 40));
        tool.PointerUp(context, new Point2(-5, -10));

        Assert.Equal(2, context.State.Selected.Count);
        Assert.Contains(EntityRef.Of(Sym(1)), context.State.Selected);
        Assert.Contains(EntityRef.Of(Sym(2)), context.State.Selected);
    }

    [Fact]
    public void Click_NearAHorizontalWire_NotExactlyOnIt_SelectsIt()
    {
        var (doc, sheet, scene) = TwoSymbols();
        var wire = NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"));
        doc = doc.Run(new AddWire(wire))
            .Run(new AddWireGraphic(sheet.Id, new Dcad.Core.Model.WireGraphic
            {
                Id = Gr(1),
                WireId = wire.Id,
                Start = new Dcad.Core.Model.PinGraphicAnchor(Sym(1), new LocalPinRef("X1", "1")),
                End = new Dcad.Core.Model.PinGraphicAnchor(Sym(2), new LocalPinRef("X1", "1")),
            }));
        sheet = doc.Sheets[S(1)];
        scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog);
        var context = NewContext(doc, sheet, scene);
        var tool = new SelectTool();

        // The wire runs along Y=0 from X=0 to X=100; click slightly off the line, within tolerance.
        tool.PointerDown(context, new Point2(50, 0.1));
        tool.PointerUp(context, new Point2(50, 0.1));

        Assert.Equal(EntityRef.Of(wire.Id), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void Cancel_ClearsPreviewAndAbortsDrag()
    {
        var (doc, sheet, scene) = TwoSymbols();
        var context = NewContext(doc, sheet, scene);
        var tool = new SelectTool();

        tool.PointerDown(context, new Point2(-5, -10));
        tool.Cancel(context);
        tool.PointerUp(context, new Point2(25, 10));

        Assert.Null(context.State.ToolPreview);
        Assert.Empty(context.State.Selected);
    }
}
