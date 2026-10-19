// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T7: PlaceSymbolTool.</summary>
public sealed class PlaceSymbolToolTests
{
    [Fact]
    public void PointerDown_EmitsPlaceSymbolAtTheClickedPosition()
    {
        var doc = Empty().Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id))).Run(new AddSheet(NewSheet(1, 1)));
        var context = new ToolContext
        {
            Document = doc,
            SheetId = S(1),
            Scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog),
            State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)),
        };
        var tool = new PlaceSymbolTool(D(1), () => Sym(1));

        tool.PointerDown(context, new Point2(42, 17));

        var command = Assert.Single(context.Commands);
        var place = Assert.IsType<PlaceSymbol>(command);
        Assert.Equal(S(1), place.SheetId);
        Assert.Equal(Sym(1), place.Symbol.Id);
        Assert.Equal(D(1), place.Symbol.DeviceId);
        Assert.Equal(new Point2(42, 17), place.Symbol.Position);
    }

    [Fact]
    public void PointerDown_UsesTheCurrentSnapPoint_WhenOneIsSet()
    {
        var doc = Empty().Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id))).Run(new AddSheet(NewSheet(1, 1)));
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)) { Snap = new SnapResult(new Point2(50, 50), SnapKind.Grid, null) };
        var context = new ToolContext
        {
            Document = doc,
            SheetId = S(1),
            Scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog),
            State = state,
        };
        var tool = new PlaceSymbolTool(D(1), () => Sym(1));

        tool.PointerDown(context, new Point2(42, 17));

        var place = Assert.IsType<PlaceSymbol>(Assert.Single(context.Commands));
        Assert.Equal(new Point2(50, 50), place.Symbol.Position);
    }

    [Fact]
    public void PointerDown_PlacesAnotherSymbol_OnEachClick()
    {
        var doc = Empty().Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id))).Run(new AddSheet(NewSheet(1, 1)));
        var context = new ToolContext
        {
            Document = doc,
            SheetId = S(1),
            Scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog),
            State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)),
        };
        var ids = new Queue<Dcad.Core.SymbolInstanceId>([Sym(1), Sym(2)]);
        var tool = new PlaceSymbolTool(D(1), ids.Dequeue);

        tool.PointerDown(context, new Point2(0, 0));
        tool.PointerDown(context, new Point2(10, 10));

        Assert.Equal(2, context.Commands.Count);
    }
}
