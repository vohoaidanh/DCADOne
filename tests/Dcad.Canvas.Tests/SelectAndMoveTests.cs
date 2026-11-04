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

/// <summary>U3.3: the selection rules of a click and a box (SE-01, SE-02) and dragging to move (SE-03...SE-05).</summary>
public sealed class SelectAndMoveTests
{
    private const double Grid = 2.5;

    private static readonly Point2 OnE1 = new(0, 0);
    private static readonly Point2 OnE2 = new(100, 0);
    private static readonly Point2 Paper = new(50, 80);

    /// <summary>Two lamps, one wire between them.</summary>
    private static Sketch Build(Func<WireTool>? newWire = null)
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }));
        return new Sketch(doc, new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)), newWire);
    }

    private static EntityRef E1 => EntityRef.Of(Sym(1));

    private static EntityRef E2 => EntityRef.Of(Sym(2));

    [Fact]
    public void Shift_AddsToTheSelection()
    {
        var s = Build();
        s.Click(OnE1);

        s.Click(OnE2, ToolModifiers.Shift);

        Assert.Equal([E1, E2], s.State.Selected.OrderBy(e => e.Id));
    }

    [Fact]
    public void Ctrl_TogglesTheItem()
    {
        var s = Build();
        s.Click(OnE1);

        s.Click(OnE2, ToolModifiers.Ctrl);
        Assert.Equal(2, s.State.Selected.Count);

        s.Click(OnE1, ToolModifiers.Ctrl);
        Assert.Equal(E2, Assert.Single(s.State.Selected));
    }

    [Fact]
    public void APlainClick_SelectsThatItemOnly()
    {
        var s = Build();
        s.State.ReplaceSelection([E1, E2]);

        s.Click(OnE2);

        Assert.Equal(E2, Assert.Single(s.State.Selected));
    }

    [Theory]
    [InlineData(ToolModifiers.None, 0)]
    [InlineData(ToolModifiers.Shift, 1)]
    [InlineData(ToolModifiers.Ctrl, 1)]
    public void EmptyPaper_ClearsOnlyWithNoModifier(ToolModifiers modifiers, int left)
    {
        var s = Build();
        s.Click(OnE1);

        s.Click(Paper, modifiers);

        Assert.Equal(left, s.State.Selected.Count);
    }

    [Fact]
    public void AWindow_WithShift_AddsToTheSelection()
    {
        var s = Build();
        s.Click(OnE1);

        s.Drag(new Point2(60, 60), new Point2(160, -60), ToolModifiers.Shift);

        Assert.Equal(2, s.State.Selected.Count);
    }

    [Fact]
    public void AWindow_WithCtrl_TogglesWhatItHolds()
    {
        var s = Build();
        s.State.ReplaceSelection([E1, E2]);

        s.Drag(new Point2(60, 60), new Point2(160, -60), ToolModifiers.Ctrl);

        Assert.Equal(E1, Assert.Single(s.State.Selected));
    }

    [Fact]
    public void AWindowAndACrossing_DifferOnAWirePartlyInside()
    {
        var s = Build().WithWire();
        var from = new Point2(40, 30);
        var to = new Point2(60, -30);

        s.Drag(from, to);
        Assert.Empty(s.State.Selected); // the wire sticks out of the window

        s.Drag(to, from);
        Assert.Contains(EntityRef.Of(W(1)), s.State.Selected);
    }

    [Fact]
    public void AShortTravel_IsAClick_NotADrag()
    {
        var s = Build();
        s.Press(OnE1);
        s.Move(new Point2(3, 0)); // under 4 px at zoom 1
        s.Release(new Point2(3, 0));

        Assert.Equal(E1, Assert.Single(s.State.Selected));
        Assert.Empty(s.Emitted);
    }

    [Fact]
    public void AShortTravelFromPaper_DrawsNoBox_AndClears()
    {
        var s = Build();
        s.Click(OnE1);
        s.Press(Paper);
        s.Move(new Point2(Paper.X + 3, Paper.Y));

        Assert.Null(s.State.ToolPreview);
        s.Release(new Point2(Paper.X + 3, Paper.Y));
        Assert.Empty(s.State.Selected);
    }

    [Fact]
    public void Dragging_AnUnselectedItem_SelectsItAndMovesIt()
    {
        var s = Build();
        s.State.ReplaceSelection([E2]);

        var move = s.DragMove(OnE1, new Point2(20, 10));

        Assert.Equal(E1, Assert.Single(s.State.Selected));
        Assert.Equal(E1, Assert.Single(move.Items));
        Assert.Equal(new Point2(20, 10), move.Delta);
    }

    [Fact]
    public void Dragging_ASelectedItem_MovesTheWholeSelection()
    {
        var s = Build();
        s.State.ReplaceSelection([E1, E2]);

        var move = s.DragMove(OnE1, new Point2(20, 10));

        Assert.Equal(new[] { E1, E2 }.ToHashSet(), move.Items.Where(i => i.Kind == EntityKind.Symbol).ToHashSet());
        Assert.Equal(2, s.State.Selected.Count);
    }

    [Fact]
    public void ShiftDragging_AnUnselectedItem_KeepsTheSelection_AndConstrains()
    {
        var s = Build();
        s.State.ReplaceSelection([E2]);

        var move = s.DragMove(OnE1, new Point2(20, 10), ToolModifiers.Shift);

        Assert.Equal(2, s.State.Selected.Count);
        Assert.Equal(new Point2(20, 0), move.Delta);
    }

    [Fact]
    public void ADrag_EmitsOneCommand()
    {
        var s = Build();
        s.DragMove(OnE1, new Point2(20, 10));

        Assert.IsType<MoveSheetItems>(Assert.Single(s.Emitted));
    }

    [Fact]
    public void WhileDragging_TheDocumentIsUntouched_AndTheGhostIsInTheState()
    {
        var s = Build().WithWire();
        s.Press(OnE1);
        s.Move(new Point2(20, 10));

        var ghost = Assert.IsType<MoveGhost>(s.State.Moving);
        Assert.Equal(new Point2(20, 10), Assert.Single(ghost.Symbols).Position);
        var wire = Assert.Single(ghost.Wires);
        Assert.Equal(s.Scene.Items.OfType<WireRenderItem>().Single().Points[^1], wire[^1]); // its far end stays
        Assert.Empty(s.Emitted);

        s.Release(new Point2(20, 10));
        Assert.Null(s.State.Moving);
    }

    [Fact]
    public void Cancel_WhileDragging_MovesNothing_AndLeavesTheSelection()
    {
        var s = Build();
        s.Press(OnE1);
        s.Move(new Point2(20, 10));

        s.Tool.Cancel(s.Context());
        s.Release(new Point2(40, 40));

        Assert.Empty(s.Emitted);
        Assert.Null(s.State.Moving);
        Assert.Equal(E1, Assert.Single(s.State.Selected));
        Assert.False(s.Tool.IsInGesture);
    }

    [Fact]
    public void TheGridApplies_ToWhatWasGrabbed_NotToThePointer()
    {
        var s = Build();
        s.Grid = Grid;

        // Grabbed 1.2 mm off the symbol's insertion point: it still lands on the grid.
        var move = s.DragMove(new Point2(1.2, 0.3), new Point2(21.2, 10.4));

        Assert.Equal(new Point2(20, 10), move.Delta);
    }

    [Fact]
    public void Alt_MovesFreely_AndLettingGoSnapsAgain()
    {
        var s = Build();
        s.Grid = Grid;
        s.Press(new Point2(0, 0));
        s.Move(new Point2(11.1, 0), ToolModifiers.Alt);
        Assert.Equal(new Point2(11.1, 0), s.Tool.MoveDelta);

        s.Move(new Point2(11.1, 0));
        Assert.Equal(new Point2(10, 0), s.Tool.MoveDelta);
    }

    [Theory]
    [InlineData(20, 5, 20, 0)]
    [InlineData(5, 20, 0, 20)]
    public void Shift_DuringADrag_KeepsToTheLargerAxis(double x, double y, double dx, double dy)
    {
        var s = Build();
        s.Press(OnE1);
        s.Move(new Point2(10, 0));

        s.Move(new Point2(x, y), ToolModifiers.Shift);

        Assert.Equal(new Point2(dx, dy), s.Tool.MoveDelta);
    }

    [Fact]
    public void Ortho_ConstrainsADrag()
    {
        var s = Build();
        s.Tool.Ortho = true;

        var move = s.DragMove(OnE1, new Point2(20, 5));

        Assert.Equal(new Point2(20, 0), move.Delta);
    }

    [Fact]
    public void AWire_ByItself_DoesNotMove_ADragFromItDrawsABox()
    {
        var s = Build().WithWire();
        var onWire = new Point2(50, s.Scene.Items.OfType<WireRenderItem>().Single().Points[0].Y);

        s.Press(onWire);
        s.Move(new Point2(onWire.X + 20, onWire.Y + 20));

        Assert.Null(s.Tool.MoveDelta);
        Assert.True(s.State.ToolPreviewIsBox);
    }

    [Fact]
    public void AWireBetweenMovedSymbols_KeepsItsShape_AWireToAFixedOneDoesNot()
    {
        var s = Build().WithWire();
        var graphic = EntityRef.Of(Gr(1));

        Assert.DoesNotContain(graphic, SheetMove.Targets(s.Sheet, [E1]));
        Assert.Contains(graphic, SheetMove.Targets(s.Sheet, [E1, E2]));
    }

    [Fact]
    public void ADragFromASymbolsText_DrawsABox_LikeOneBesideIt()
    {
        var s = Build();
        var tag = s.Scene.Items.OfType<SymbolTextRenderItem>().First();
        var from = new Point2(tag.Bounds.MinX - 0.3, tag.Bounds.MinY);

        s.Press(from);
        s.Move(new Point2(from.X - 20, from.Y + 40));

        Assert.Null(s.Tool.MoveDelta);
        Assert.True(s.State.ToolPreviewIsBox);
    }

    [Fact]
    public void ADragFromAnOffSheetArrow_ShowsWhatAReleaseMakes()
    {
        var s = Build().WithOffSheetWire(new Point2(30.7, 40.2));
        s.Grid = Grid;

        s.Press(new Point2(30.7, 40.2));
        s.Move(new Point2(50, 60));

        var wire = Assert.Single(Assert.IsType<MoveGhost>(s.State.Moving).Wires);
        Assert.Equal(s.Scene.Items.OfType<WireRenderItem>().Single().Points[0], wire[0]); // the pin end stays on its symbol
        Assert.Equal(50, wire[^1].X, 6); // and the arrow, not the press, lands on the grid
        Assert.Equal(60, wire[^1].Y, 6);
    }

    [Fact]
    public void ADragFromATextOnTheSymbolsBody_MovesTheSymbol()
    {
        var s = Build();
        s.State.Viewport = s.State.Viewport with { Zoom = 10 };
        var body = s.Scene.Items.OfType<SymbolRefRenderItem>().First(i => i.Owner == E1).Bounds;
        var on = new Point2((body.MinX + body.MaxX) / 2, (body.MinY + body.MaxY) / 2);
        s.ExtraItems.Add(new SymbolTextRenderItem
        {
            Owner = E1,
            Bounds = new Rect2(on.X, on.Y, on.X + 0.1, on.Y + 0.1),
            Kind = SymbolTextKind.Tag,
            Position = on,
            Text = "E1",
            HeightMm = 0.1, // too small to be drawn, so not a text drag
        });
        Assert.IsType<SymbolTextRenderItem>(SelectTool.HitTest(s.Scene, on, s.State.Viewport.Zoom));

        s.Press(on);
        s.Move(new Point2(on.X + 20, on.Y + 20));

        Assert.NotNull(s.Tool.MoveDelta);
    }

    private static WireTool NewWireTool() => new((a, b) => NewWire(1, "1", a, b), () => Gr(1));

    [Fact]
    public void ADragFromAFreePin_ToAnotherPin_DrawsAWire()
    {
        var s = Build(NewWireTool);
        var pins = s.Scene.Items.OfType<PinMarkerRenderItem>().ToList();
        var from = pins.First(p => p.Owner == E1);
        var to = pins.First(p => p.Owner == E2);

        s.Press(from.Position);
        s.Move(new Point2(from.Position.X + 30, from.Position.Y));
        Assert.Null(s.Tool.MoveDelta);
        Assert.NotNull(s.State.ToolPreview);
        Assert.True(s.State.EmphasizeFreePins);

        s.Release(to.Position);

        var add = Assert.IsType<Transaction>(Assert.Single(s.Emitted));
        Assert.Single(add.Commands.OfType<AddWire>());
        Assert.False(s.State.EmphasizeFreePins);
        Assert.Null(s.State.ToolPreview);
    }

    [Fact]
    public void ADragFromAFreePin_ReleasedOnPaper_DrawsNothing()
    {
        var s = Build(NewWireTool);
        var from = s.Scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == E1);

        s.Press(from.Position);
        s.Move(Paper);
        s.Release(Paper);

        Assert.Empty(s.Emitted);
        Assert.Null(s.State.ToolPreview);
        Assert.False(s.Tool.IsInGesture);
    }

    [Fact]
    public void ADragFromPaperBesideAFreePin_IsAWindow()
    {
        var s = Build(NewWireTool);
        var left = s.Scene.Items.OfType<PinMarkerRenderItem>().Where(p => p.Owner == E1).MinBy(p => p.Position.X)!;
        var beside = new Point2(left.Position.X - 6, left.Position.Y); // within the pin's 8 px, past the 4 px that pick an item
        Assert.Null(SelectTool.HitTest(s.Scene, beside, 1));

        s.Press(beside);
        s.Move(new Point2(beside.X - 20, beside.Y - 20));

        Assert.False(s.Tool.IsDrawingWire);
    }

    [Fact]
    public void ADragFromAPinWithAWire_MovesTheSymbol()
    {
        var s = Build(NewWireTool).WithWire();
        var from = s.Scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == E1 && p.Connected);

        s.Press(from.Position);
        s.Move(new Point2(from.Position.X + 30, from.Position.Y));

        Assert.NotNull(s.Tool.MoveDelta);
    }

    [Fact]
    public void AClickOnAFreePin_SelectsItsSymbol()
    {
        var s = Build(NewWireTool);
        var from = s.Scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Owner == E1);

        s.Click(from.Position);

        Assert.Equal(E1, Assert.Single(s.State.Selected));
        Assert.Empty(s.Emitted);
    }

    [Fact]
    public void TheTargets_LeaveOutWhatThePageLacksAndTheWiresThemselves()
    {
        var s = Build().WithWire();

        var targets = SheetMove.Targets(s.Sheet, [E1, EntityRef.Of(W(1)), EntityRef.Of(Sym(9)), EntityRef.Of(D(1))]);

        Assert.Equal(E1, Assert.Single(targets));
    }

    /// <summary>A document, a tool and the commands it emitted, so the tests read as gestures.</summary>
    private sealed class Sketch(ProjectDocument document, InteractionState state, Func<WireTool>? newWire)
    {
        private ProjectDocument _document = document;

        public InteractionState State { get; } = state;

        public SelectTool Tool { get; } = new() { NewWireTool = newWire };

        public List<IDocumentCommand> Emitted { get; } = [];

        public double? Grid { get; set; }

        public Sheet Sheet => _document.Sheets[S(1)];

        public List<RenderItem> ExtraItems { get; } = [];

        public Scene Scene => new([.. SceneBuilder.Build(Sheet, _document, TestParts.Catalog).Items, .. ExtraItems]);

        public Sketch WithWire()
        {
            _document = _document
                .Run(new AddWire(NewWire(1, "1", Pin(1, "1"), Pin(2, "1"))))
                .Run(new AddWireGraphic(S(1), new WireGraphic
                {
                    Id = Gr(1),
                    WireId = W(1),
                    Start = new PinGraphicAnchor(Sym(1), new LocalPinRef("X1", "1")),
                    End = new PinGraphicAnchor(Sym(2), new LocalPinRef("X1", "1")),
                }));
            return this;
        }

        public Sketch WithOffSheetWire(Point2 arrow)
        {
            _document = _document
                .Run(new AddWire(NewWire(1, "1", Pin(1, "1"), Pin(2, "1"))))
                .Run(new AddWireGraphic(S(1), new WireGraphic
                {
                    Id = Gr(1),
                    WireId = W(1),
                    Start = new PinGraphicAnchor(Sym(1), new LocalPinRef("X1", "1")),
                    End = new OffSheetAnchor(arrow, Direction.Right),
                }));
            return this;
        }

        public ToolContext Context(ToolModifiers modifiers = ToolModifiers.None) => new()
        {
            Document = _document,
            SheetId = S(1),
            Scene = Scene,
            State = State,
            Modifiers = modifiers,
            SnapToGrid = Grid is { } step ? p => new Point2(Math.Round(p.X / step) * step, Math.Round(p.Y / step) * step) : null,
        };

        public void Press(Point2 point, ToolModifiers modifiers = ToolModifiers.None) => Tool.PointerDown(Context(modifiers), point);

        public void Move(Point2 point, ToolModifiers modifiers = ToolModifiers.None) => Tool.PointerMove(Context(modifiers), point);

        public void Release(Point2 point, ToolModifiers modifiers = ToolModifiers.None)
        {
            var context = Context(modifiers);
            Tool.PointerUp(context, point);
            Emitted.AddRange(context.Commands);
        }

        public void Click(Point2 point, ToolModifiers modifiers = ToolModifiers.None)
        {
            Press(point, modifiers);
            Release(point, modifiers);
        }

        public void Drag(Point2 from, Point2 to, ToolModifiers modifiers = ToolModifiers.None)
        {
            Press(from, modifiers);
            Move(to, modifiers);
            Release(to, modifiers);
        }

        public MoveSheetItems DragMove(Point2 from, Point2 to, ToolModifiers modifiers = ToolModifiers.None)
        {
            Drag(from, to, modifiers);
            return Assert.IsType<MoveSheetItems>(Assert.Single(Emitted));
        }

        private static PinRef Pin(int device, string pin) => new(D(device), "X1", pin);
    }
}
