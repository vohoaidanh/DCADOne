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

/// <summary>WR-10, WR-11: the grips of a selected wire.</summary>
public sealed class WireReshapeTests
{
    private static readonly Point2 A = new(0, 0);
    private static readonly Point2 B = new(30, 20);
    private static readonly Point2[] Z = [A, new(15, 0), new(15, 20), B];

    [Fact]
    public void AddBend_PutsANotchInTheSegment_AtThePoint()
    {
        // Z's middle segment (15,0)-(15,20): a 5 mm notch centred at y = 10, out to the left.
        Assert.Equal(
            [A, new Point2(15, 0), new Point2(15, 7.5), new Point2(10, 7.5), new Point2(10, 12.5), new Point2(15, 12.5), new Point2(15, 20), B],
            ManualProfile.AddBend(Z, 1, new Point2(15.2, 10)));

        // Near an end the notch stays inside the segment; a segment shorter than the notch takes none.
        Assert.Equal(new Point2(1, 0), ManualProfile.AddBend(Z, 0, new Point2(1, 0))![1]);
        Assert.Null(ManualProfile.AddBend([A, new Point2(4, 0)], 0, new Point2(2, 0)));
    }

    [Fact]
    public void RemoveBend_TakesTheNotchOutInOneStep_OrRefusesToTurnAnEnd()
    {
        var bent = ManualProfile.AddBend([A, new Point2(30, 0)], 0, new Point2(15, 0))!;

        Assert.Equal([A, new Point2(30, 0)], ManualProfile.RemoveBend(bent, 2)); // either outer corner of the notch
        Assert.Equal([A, new Point2(30, 0)], ManualProfile.RemoveBend(bent, 3));
        Assert.Null(ManualProfile.RemoveBend(Z, 1)); // a corner next to an end: the wire would leave its pin the other way
        Assert.Null(ManualProfile.RemoveBend(Z, 2));
    }

    [Fact]
    public void MoveSegment_KeepsItsNeighboursConnected_AndTheWireOrthogonal()
    {
        Assert.Equal([A, new Point2(20, 0), new Point2(20, 20), B], ManualProfile.MoveSegment(Z, 1, new Point2(20, 7)));
    }

    [Fact]
    public void MoveSegment_ThatWouldRunAnEndBackwards_IsRefused()
    {
        Assert.Null(ManualProfile.MoveSegment(Z, 1, new Point2(-5, 0)));
        Assert.Null(ManualProfile.MoveSegment(Z, 1, new Point2(35, 0)));
    }

    [Fact]
    public void MoveSegment_AlongItself_ChangesNothing()
    {
        Assert.Equal(Z, ManualProfile.MoveSegment(Z, 1, new Point2(15, 7)));
    }

    [Fact]
    public void MoveSegment_WithAViaPointOnAnEnd_StillKnowsWhichWayTheWireLeaves()
    {
        Point2[] repeated = [A, A, new(15, 0), new(15, 20), B, B];

        Assert.Equal([A, new Point2(20, 0), new Point2(20, 20), B], ManualProfile.MoveSegment(repeated, 2, new Point2(20, 7)));
    }

    [Fact]
    public void ASegmentGrip_GoesBeforeAnEndInTheSameSpot()
    {
        var wire = Wire([new(0, 0), new(5, 0), new(5, 10), new(5, 10), new(5, 10)], startOnPin: false, endOnPin: true);

        var handle = WireHandles.At(new Scene([wire]), [wire.Owner], new Point2(5, 10), zoom: 2);

        Assert.False(handle!.Value.IsEnd);
    }

    [Fact]
    public void AGrip_IsOnEveryInnerSegment_AndEachPinEnd()
    {
        var wire = Wire(Z, startOnPin: true, endOnPin: false);

        var handles = WireHandles.Of(wire).ToList();

        Assert.Equal(new Point2(0, 0), handles[0].Position);
        Assert.True(handles[0].IsEnd);
        Assert.Equal(new Point2(15, 10), Assert.Single(handles, h => !h.IsEnd).Position);
        Assert.Equal(2, handles.Count); // no end grip on the off-sheet end, none on a stub
    }

    private static WireRenderItem Wire(Point2[] points, bool startOnPin, bool endOnPin) => new()
    {
        Owner = EntityRef.Of(W(1)),
        Bounds = new Rect2(0, 0, 30, 20),
        Points = Dcad.Core.Collections.ValueList.From(points),
        StartOnPin = startOnPin,
        EndOnPin = endOnPin,
    };

    /// <summary>Three lamps; E1.2 to E2.1 is wired, and E3 stands free.</summary>
    private static (SelectTool Tool, ToolContext Context, WireRenderItem Wire, ProjectDocument Doc) Wired(WireRouting routing = WireRouting.Auto)
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(3, "E3", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 40) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(3), DeviceId = D(3), Position = new Point2(100, -60) }))
            .Run(new AddWire(NewWire(1, "1", new PinRef(D(1), "X1", "2"), new PinRef(D(2), "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
            }));
        if (routing == WireRouting.Manual)
        {
            var path = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog).Items.OfType<WireRenderItem>().Single().Points;
            doc = doc.Run(new SetWireRouting(S(1), [Gr(1)], WireRouting.Manual, Dcad.Core.Collections.ValueList.From(path.Skip(1).Take(path.Count - 2))));
        }

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);
        var state = new InteractionState(new Viewport(Point2.Origin, 2, 800, 600));
        state.ReplaceSelection([EntityRef.Of(W(1))]);
        var context = new ToolContext { Document = doc, SheetId = S(1), Scene = scene, State = state };
        return (new SelectTool(), context, scene.Items.OfType<WireRenderItem>().Single(), doc);
    }

    private static Point2 Middle(WireRenderItem wire) => WireHandles.Of(wire).Single(h => !h.IsEnd).Position;

    [Fact]
    public void DraggingASegmentGrip_MakesTheWireManual_InOneCommand()
    {
        var (tool, context, wire, doc) = Wired();
        var grip = Middle(wire);

        tool.PointerDown(context, grip);
        tool.PointerMove(context, new Point2(grip.X + 10, grip.Y));
        Assert.Single(Assert.IsType<MoveGhost>(context.State.Moving).Wires);
        tool.PointerUp(context, new Point2(grip.X + 10, grip.Y));

        var command = Assert.IsType<SetWireRouting>(Assert.Single(context.Commands));
        var after = doc.Run(command).Sheets[S(1)].WireGraphics[Gr(1)];
        Assert.Equal(WireRouting.Manual, after.Routing);
        Assert.Equal([new Point2(grip.X + 10, wire.Points[1].Y), new Point2(grip.X + 10, wire.Points[2].Y)], after.Vertices);
        Assert.Null(context.State.Moving);
    }

    [Fact]
    public void ASegmentGrip_ClickedNotDragged_WritesNothing()
    {
        var (tool, context, wire, _) = Wired();
        var grip = Middle(wire);

        tool.PointerDown(context, grip);
        tool.PointerUp(context, grip);

        Assert.Empty(context.Commands);
        Assert.Equal(EntityRef.Of(W(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void ASegmentGrip_SnapsAcrossItself_AndAltFrees()
    {
        var (tool, context, wire, _) = Wired();
        var grip = Middle(wire);
        var snapped = new ToolContext { Document = context.Document, SheetId = S(1), Scene = context.Scene, State = context.State, SnapToGrid = p => new Point2(Math.Round(p.X / 2.5) * 2.5, Math.Round(p.Y / 2.5) * 2.5) };

        tool.PointerDown(snapped, grip);
        tool.PointerUp(snapped, new Point2(grip.X + 10.9, grip.Y));

        var command = Assert.IsType<SetWireRouting>(Assert.Single(snapped.Commands));
        Assert.Equal(Math.Round((grip.X + 10.9) / 2.5) * 2.5, command.Vertices![0].X);
    }

    [Fact]
    public void ASegmentGrip_WithAltHeldAtThePress_IsNotSnapped()
    {
        var (tool, context, wire, _) = Wired();
        var grip = Middle(wire);
        var free = new ToolContext { Document = context.Document, SheetId = S(1), Scene = context.Scene, State = context.State, Modifiers = ToolModifiers.Alt, SnapToGrid = p => new Point2(Math.Round(p.X / 2.5) * 2.5, Math.Round(p.Y / 2.5) * 2.5) };

        tool.PointerDown(free, grip);
        tool.PointerUp(free, new Point2(grip.X + 10.9, grip.Y));

        var command = Assert.IsType<SetWireRouting>(Assert.Single(free.Commands));
        Assert.Equal(grip.X + 10.9, command.Vertices![0].X);
    }

    [Fact]
    public void ASegmentGrip_DraggedAlongItself_WritesNothing_AndTheWireStaysAuto()
    {
        var (tool, context, wire, _) = Wired();
        var grip = Middle(wire);
        var along = Math.Abs(wire.Points[1].X - wire.Points[2].X) < 1e-6 ? new Point2(grip.X, grip.Y + 5) : new Point2(grip.X + 5, grip.Y);

        tool.PointerDown(context, grip);
        tool.PointerMove(context, along);
        tool.PointerUp(context, along);

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void AClickOnAGrip_IsAClick_ItSelectsWhatIsUnderIt()
    {
        var (tool, context, wire, _) = Wired();
        context.State.ReplaceSelection([EntityRef.Of(W(1)), EntityRef.Of(Sym(3))]);
        var grip = Middle(wire);

        tool.PointerDown(context, grip);
        tool.PointerUp(context, grip);

        Assert.Equal(EntityRef.Of(W(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void AClickOnAnEndGrip_BesideAnotherPin_DoesNotReconnect()
    {
        var (tool, context, wire, doc) = Wired();
        var own = context.Scene.Items.OfType<PinMarkerRenderItem>().Single(p => p.Owner == EntityRef.Of(Sym(2)) && p.Pin.Pin == "1").Position;
        var other = context.Scene.Items.OfType<PinMarkerRenderItem>().Single(p => p.Owner == EntityRef.Of(Sym(2)) && p.Pin.Pin == "2").Position;
        var apart = Math.Max(Math.Abs(other.X - own.X), Math.Abs(other.Y - own.Y));
        var zoom = 8 / apart; // the pins are 8 px apart: a press 5 px off the wire's end is nearer the other pin, and still on the grip
        var state = new InteractionState(new Viewport(Point2.Origin, zoom, 800, 600));
        state.ReplaceSelection([EntityRef.Of(W(1))]);
        var zoomedOut = new ToolContext { Document = doc, SheetId = S(1), Scene = context.Scene, State = state };
        var press = new Point2(own.X + ((other.X - own.X) * 5 / 8), own.Y + ((other.Y - own.Y) * 5 / 8));
        Assert.Equal(wire.Points[^1], own);

        tool.PointerDown(zoomedOut, press);
        tool.PointerUp(zoomedOut, press);

        Assert.Empty(zoomedOut.Commands);
    }

    [Fact]
    public void AManualWire_ReconnectedToAPinFacingAnotherWay_GoesAuto_AndSaysSo()
    {
        var (tool, context, wire, doc) = Wired(WireRouting.Manual);
        var target = context.Scene.Items.OfType<PinMarkerRenderItem>().Single(p => p.Owner == EntityRef.Of(Sym(3)) && p.Direction != wire.EndLeaving);

        tool.PointerDown(context, wire.Points[^1]);
        tool.PointerMove(context, target.Position);
        tool.PointerUp(context, target.Position);

        var after = doc.Run(Assert.IsType<Transaction>(Assert.Single(context.Commands)));
        Assert.Equal(WireRouting.Auto, after.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
        Assert.Equal(1, context.WiresWentAuto);
    }

    [Fact]
    public void ACancelledGrip_WritesNothing()
    {
        var (tool, context, wire, _) = Wired();
        var grip = Middle(wire);

        tool.PointerDown(context, grip);
        tool.PointerMove(context, new Point2(grip.X + 10, grip.Y));
        tool.Cancel(context);
        tool.PointerUp(context, new Point2(grip.X + 10, grip.Y));

        Assert.Empty(context.Commands);
        Assert.Null(context.State.Moving);
    }

    [Fact]
    public void AGrip_OnlyAnswersForASelectedWire()
    {
        var (tool, context, wire, _) = Wired();
        context.State.ReplaceSelection([]);
        var grip = Middle(wire);

        tool.PointerDown(context, grip);
        tool.PointerUp(context, new Point2(grip.X + 10, grip.Y));

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void DraggingAnEndOntoAnotherPin_Reconnects_InOneStep()
    {
        var (tool, context, wire, doc) = Wired();
        var target = context.Scene.Items.OfType<PinMarkerRenderItem>().Single(p => p.Owner == EntityRef.Of(Sym(3)) && p.Pin.Pin == "1");

        tool.PointerDown(context, wire.Points[^1]);
        tool.PointerMove(context, new Point2(target.Position.X, target.Position.Y + 10));
        Assert.NotNull(context.State.Moving);
        tool.PointerUp(context, target.Position);

        var after = doc.Run(Assert.IsType<Transaction>(Assert.Single(context.Commands)));
        Assert.Equal(new PinRef(D(3), "X1", "1"), after.Wires[W(1)].B);
        Assert.Equal(new PinGraphicAnchor(Sym(3), new("X1", "1")), after.Sheets[S(1)].WireGraphics[Gr(1)].End);
        Assert.Equal(WireRouting.Auto, after.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
    }

    [Fact]
    public void AnEndDroppedOnPaper_SnapsBack()
    {
        var (tool, context, wire, _) = Wired();

        tool.PointerDown(context, wire.Points[^1]);
        tool.PointerMove(context, new Point2(50, 90));
        tool.PointerUp(context, new Point2(50, 90));

        Assert.Empty(context.Commands);
        Assert.Null(context.State.Moving);
    }

    [Fact]
    public void AnEndDroppedOnItsOwnPin_WritesNothing()
    {
        var (tool, context, wire, _) = Wired();

        tool.PointerDown(context, wire.Points[^1]);
        tool.PointerMove(context, new Point2(wire.Points[^1].X + 10, wire.Points[^1].Y));
        tool.PointerUp(context, wire.Points[^1]);

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void AGrip_ChangesTheCursorsHint()
    {
        var (tool, context, wire, _) = Wired();

        tool.PointerMove(context, Middle(wire));
        Assert.True(tool.IsOverHandle);

        tool.PointerMove(context, new Point2(-200, -200));
        Assert.False(tool.IsOverHandle);
    }

    [Fact]
    public void AHeldGrip_KeepsTheCursorsHint_UntilItEnds()
    {
        var (tool, context, wire, _) = Wired();
        var grip = Middle(wire);

        tool.PointerDown(context, grip);
        tool.PointerMove(context, new Point2(grip.X + 40, grip.Y + 40));
        Assert.True(tool.IsOverHandle);
        Assert.True(tool.IsDraggingSegment);

        tool.Cancel(context);
        Assert.False(tool.IsOverHandle);
    }

    [Fact]
    public void WithAModifier_AGripIsNotPicked_SoShiftStillAddsToTheSelection()
    {
        var (tool, context, wire, _) = Wired();
        var shift = new ToolContext { Document = context.Document, SheetId = S(1), Scene = context.Scene, State = context.State, Modifiers = ToolModifiers.Ctrl };

        tool.PointerDown(shift, Middle(wire));
        tool.PointerUp(shift, Middle(wire));

        Assert.Empty(context.State.Selected); // Ctrl toggled the wire off
    }

    [Fact]
    public void TheGrips_AreDrawnOnlyForASelectedWire_AndDoNotThrow()
    {
        var (_, context, _, _) = Wired();
        using var bitmap = new SkiaSharp.SKBitmap(200, 200);
        using var canvas = new SkiaSharp.SKCanvas(bitmap);

        Renderer.DrawInteraction(canvas, context.State.Viewport, context.State.Snapshot(), scene: context.Scene);
        context.State.ReplaceSelection([]);
        Renderer.DrawInteraction(canvas, context.State.Viewport, context.State.Snapshot(), scene: context.Scene);
    }
}
