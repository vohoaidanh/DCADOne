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

/// <summary>WR-04, WR-08, WR-09: wires when what they connect moves.</summary>
public sealed class WireFollowTests
{
    private static readonly Point2 A = new(0, 0);
    private static readonly Point2 B = new(30, 20);

    /// <summary>Out right, up at x = 15, on to the right.</summary>
    private static readonly Point2[] Z = [A, new(15, 0), new(15, 20), B];

    [Fact]
    public void Follow_TheFirstSegmentStretches_AndTheMiddleStays()
    {
        var path = ManualProfile.Follow(Z, new Point2(0, 5), B);

        Assert.Equal([new Point2(0, 5), new Point2(15, 5), new Point2(15, 20), B], path);
    }

    [Fact]
    public void Follow_AlongTheFirstSegment_ChangesOnlyItsLength()
    {
        var path = ManualProfile.Follow(Z, new Point2(5, 0), B);

        Assert.Equal([new Point2(5, 0), new Point2(15, 0), new Point2(15, 20), B], path);
    }

    [Fact]
    public void Follow_TheLastEnd_Likewise()
    {
        var path = ManualProfile.Follow(Z, A, new Point2(30, 25));

        Assert.Equal([A, new Point2(15, 0), new Point2(15, 25), new Point2(30, 25)], path);
    }

    [Fact]
    public void Follow_AMiddleSegmentMayFlip_TheShapeIsStillThere()
    {
        var path = ManualProfile.Follow(Z, new Point2(0, 30), B);

        Assert.Equal([new Point2(0, 30), new Point2(15, 30), new Point2(15, 20), B], path);
    }

    [Fact]
    public void Follow_AnEndPastTheMiddle_GivesUp()
    {
        Assert.Null(ManualProfile.Follow(Z, new Point2(20, 0), B)); // the first segment would run backwards
        Assert.Null(ManualProfile.Follow(Z, A, new Point2(10, 20)));
    }

    [Fact]
    public void Follow_ACornerBetweenTheEnds_FollowsBoth()
    {
        Point2[] l = [A, new(30, 0), B];

        Assert.Equal([new Point2(0, 5), new Point2(30, 5), B], ManualProfile.Follow(l, new Point2(0, 5), B));
        Assert.Equal([A, new Point2(40, 0), new Point2(40, 20)], ManualProfile.Follow(l, A, new Point2(40, 20)));
    }

    [Fact]
    public void Follow_AStraightManualWire_StaysOnlyWhileItIsStraight()
    {
        Point2[] line = [A, new(30, 0)];

        Assert.Equal([new Point2(5, 0), new Point2(30, 0)], ManualProfile.Follow(line, new Point2(5, 0), new Point2(30, 0)));
        Assert.Null(ManualProfile.Follow(line, new Point2(0, 5), new Point2(30, 0)));
    }

    [Fact]
    public void Follow_ASegmentCollapsedToNothing_IsDropped()
    {
        var path = ManualProfile.Follow(Z, new Point2(0, 20), B);

        Assert.Equal([new Point2(0, 20), B], path);
    }

    [Fact]
    public void Follow_AViaPointOnAnEnd_DoesNotCostTheShape()
    {
        Point2[] repeated = [A, A, new(15, 0), new(15, 20), B];

        Assert.Equal([new Point2(0, 5), new Point2(15, 5), new Point2(15, 20), B], ManualProfile.Follow(repeated, new Point2(0, 5), B));
    }

    /// <summary>Two lamps with one drawing between them.</summary>
    private static Sheet WithWire(out Scene scene, WireRouting routing = WireRouting.Auto, params Point2[] vertices)
    {
        var doc = TwoLamps(routing, vertices);
        var sheet = doc.Sheets[S(1)];
        scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog);
        return sheet;
    }

    private static ProjectDocument TwoLamps(WireRouting routing, Point2[] vertices) =>
        Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 40) }))
            .Run(new AddWire(NewWire(1, "1", new PinRef(D(1), "X1", "2"), new PinRef(D(2), "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
                Routing = routing,
                Vertices = Dcad.Core.Collections.ValueList.From(vertices),
            }));

    [Fact]
    public void AnAutoWire_InTheGhost_IsTheRouteItWillTake()
    {
        var sheet = WithWire(out var scene);
        var delta = new Point2(10, 15);
        var wire = scene.Items.OfType<WireRenderItem>().Single();

        var ghost = SheetMove.Preview(scene, sheet, SheetMove.Targets(sheet, [EntityRef.Of(Sym(1))]), delta);

        var expected = WireRouter.Route(wire.Points[0] + delta, wire.StartLeaving, wire.Points[^1], wire.EndLeaving);
        Assert.Equal(expected, Assert.Single(ghost.Wires));
    }

    [Fact]
    public void AnAutoWire_IsNotRewritten_WhenASymbolMoves()
    {
        var sheet = WithWire(out var scene);

        var move = SheetMove.Move(scene, sheet, SheetMove.Targets(sheet, [EntityRef.Of(Sym(1))]), new Point2(10, 15));

        Assert.IsType<MoveSheetItems>(move.Command);
        Assert.Equal(0, move.WentAuto);
    }

    [Fact]
    public void AManualWire_KeepsItsShape_InOneStep_AndTheGhostSaysSo()
    {
        WithWire(out var first);
        var from = first.Items.OfType<WireRenderItem>().Single().Points[0];
        var to = first.Items.OfType<WireRenderItem>().Single().Points[^1];
        var middle = (from.X + to.X) / 2;
        var sheet = WithWire(out var scene, WireRouting.Manual, new Point2(middle, from.Y), new Point2(middle, to.Y));
        var delta = new Point2(5, 10);
        var targets = SheetMove.Targets(sheet, [EntityRef.Of(Sym(1))]);

        var move = SheetMove.Move(scene, sheet, targets, delta);
        var ghost = SheetMove.Preview(scene, sheet, targets, delta);

        var transaction = Assert.IsType<Transaction>(move.Command);
        var graphic = transaction.Commands.OfType<UpdateWireGraphic>().Single().Graphic;
        Assert.Equal(WireRouting.Manual, graphic.Routing);
        Assert.Equal([new Point2(middle, from.Y + 10), new Point2(middle, to.Y)], graphic.Vertices);
        Assert.Equal([from + delta, new Point2(middle, from.Y + 10), new Point2(middle, to.Y), to], Assert.Single(ghost.Wires));
        Assert.Equal(0, move.WentAuto);
    }

    [Fact]
    public void AManualWire_ThatCannotKeepItsShape_GoesBackToAuto_AndSaysSo()
    {
        WithWire(out var firstScene);
        var from = firstScene.Items.OfType<WireRenderItem>().Single().Points[0];
        var to = firstScene.Items.OfType<WireRenderItem>().Single().Points[^1];
        var middle = (from.X + to.X) / 2;
        var sheet = WithWire(out var scene, WireRouting.Manual, new Point2(middle, from.Y), new Point2(middle, to.Y));
        var targets = SheetMove.Targets(sheet, [EntityRef.Of(Sym(1))]);

        var move = SheetMove.Move(scene, sheet, targets, new Point2(middle + 10, 0)); // past the middle

        var graphic = Assert.IsType<Transaction>(move.Command).Commands.OfType<UpdateWireGraphic>().Single().Graphic;
        Assert.Equal(WireRouting.Auto, graphic.Routing);
        Assert.Empty(graphic.Vertices);
        Assert.Equal(1, move.WentAuto);
    }

    [Fact]
    public void AWireBetweenTwoMovedSymbols_MovesRigidly()
    {
        WithWire(out var firstScene);
        var from = firstScene.Items.OfType<WireRenderItem>().Single().Points[0];
        var to = firstScene.Items.OfType<WireRenderItem>().Single().Points[^1];
        var sheet = WithWire(out var scene, WireRouting.Manual, new Point2(50, from.Y), new Point2(50, to.Y));
        var targets = SheetMove.Targets(sheet, [EntityRef.Of(Sym(1)), EntityRef.Of(Sym(2))]);
        var delta = new Point2(5, 10);

        var move = SheetMove.Move(scene, sheet, targets, delta);
        var ghost = SheetMove.Preview(scene, sheet, targets, delta);

        var items = Assert.IsType<MoveSheetItems>(move.Command).Items;
        Assert.Contains(EntityRef.Of(Gr(1)), items); // its vertices go along
        Assert.Equal([from + delta, new Point2(55, from.Y + 10), new Point2(55, to.Y + 10), to + delta], Assert.Single(ghost.Wires));
    }

    [Fact]
    public void AnAutoWireBetweenTwoMovedSymbols_InTheGhost_IsTheRouteItWillTake()
    {
        var sheet = WithWire(out var scene);
        var wire = scene.Items.OfType<WireRenderItem>().Single();
        var delta = new Point2(0.7, 0.3); // off the grid the router's middle line does not go along with the ends
        var targets = SheetMove.Targets(sheet, [EntityRef.Of(Sym(1)), EntityRef.Of(Sym(2))]);

        var ghost = SheetMove.Preview(scene, sheet, targets, delta);

        Assert.Equal(WireRouter.Route(wire.Points[0] + delta, wire.StartLeaving, wire.Points[^1] + delta, wire.EndLeaving), Assert.Single(ghost.Wires));
    }

    [Fact]
    public void AManualDrawingHeldByItself_InTheGhost_IsWhatTheCommandDoes()
    {
        var sheet = WithWire(out var scene, WireRouting.Manual, new Point2(50, 0), new Point2(50, 40));
        var targets = new HashSet<EntityRef> { EntityRef.Of(Gr(1)) };
        var wire = scene.Items.OfType<WireRenderItem>().Single();

        var ghost = SheetMove.Preview(scene, sheet, targets, new Point2(5, 0));

        Assert.IsType<MoveSheetItems>(SheetMove.Move(scene, sheet, targets, new Point2(5, 0)).Command);
        Assert.Equal([wire.Points[0], new Point2(55, 0), new Point2(55, 40), wire.Points[^1]], Assert.Single(ghost.Wires));
    }

    [Fact]
    public void AToolRelease_CountsTheWiresThatWentAuto_ForTheHost()
    {
        WithWire(out var firstScene);
        var from = firstScene.Items.OfType<WireRenderItem>().Single().Points[0];
        var to = firstScene.Items.OfType<WireRenderItem>().Single().Points[^1];
        var middle = (from.X + to.X) / 2;
        var doc = TwoLamps(WireRouting.Manual, [new Point2(middle, from.Y), new Point2(middle, to.Y)]);
        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        state.ReplaceSelection([EntityRef.Of(Sym(1))]);
        var context = new ToolContext { Document = doc, SheetId = S(1), Scene = scene, State = state };
        var tool = new MoveTool();

        tool.PointerDown(context, Point2.Origin);
        tool.PointerUp(context, new Point2(middle + 10, 0)); // past the middle

        Assert.IsType<Transaction>(Assert.Single(context.Commands));
        Assert.Equal(1, context.WiresWentAuto);
    }

    [Fact]
    public void AnArrowMoved_ByItself_KeepsAManualProfileToItsPin()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new AddWire(NewWire(1, "1", new PinRef(D(1), "X1", "2"), new PinRef(D(2), "X1", "1"))));
        var scene0 = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);
        var pin = scene0.Items.OfType<PinMarkerRenderItem>().Single(p => p.Pin.Pin == "2").Position;
        doc = doc.Run(new AddWireGraphic(S(1), new WireGraphic
        {
            Id = Gr(1),
            WireId = W(1),
            Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
            End = new OffSheetAnchor(new Point2(100, 40), Direction.Right),
            Routing = WireRouting.Manual,
            Vertices = [new Point2(50, pin.Y), new Point2(50, 40)],
        }));
        var sheet = doc.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog);

        var move = SheetMove.Move(scene, sheet, SheetMove.Targets(sheet, [EntityRef.Of(Gr(1))]), new Point2(10, 5));

        var after = doc.Run(move.Command).Sheets[S(1)].WireGraphics[Gr(1)];
        Assert.Equal(new Point2(110, 45), Assert.IsType<OffSheetAnchor>(after.End).Position);
        Assert.Equal([new Point2(50, pin.Y), new Point2(50, 45)], after.Vertices);
    }

    [Fact]
    public void AWireThatDoesNotTouchTheMove_IsLeftAlone()
    {
        var sheet = WithWire(out var scene);

        Assert.Empty(SheetMove.Preview(scene, sheet, new HashSet<EntityRef>(), new Point2(5, 5)).Wires);
        Assert.Empty(SheetMove.Preview(scene, sheet, new HashSet<EntityRef> { EntityRef.Of(new SignalLabelId(Guid.NewGuid())) }, new Point2(5, 5)).Wires);
    }
}
