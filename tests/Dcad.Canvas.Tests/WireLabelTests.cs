// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using SkiaSharp;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>WR-16, WR-17: numbers and colours on the wires.</summary>
public sealed class WireLabelTests
{
    private static readonly Point2[] Z = [new(0, 0), new(10, 0), new(10, 40), new(50, 40)];

    private static readonly Point2[] Upright = [new(0, 0), new(0, 40)];

    [Fact]
    public void TheNumber_IsCentredOnTheLongestHorizontalSegment_ClearOfTheLine()
    {
        var (position, vertical, bounds) = WireLabels.Place(Z, 0, "14", 2);

        Assert.False(vertical);
        Assert.Equal(41, position.Y); // 1 mm above the line
        Assert.Equal(30, (bounds.MinX + bounds.MaxX) / 2, 3);
    }

    [Fact]
    public void WithNoHorizontalSegment_ItRunsUpTheLongestOne()
    {
        var (_, vertical, bounds) = WireLabels.Place(Upright, 0, "14", 2);

        Assert.True(vertical);
        Assert.True(bounds.MaxX <= -1, "left of the line");
        Assert.Equal(20, (bounds.MinY + bounds.MaxY) / 2, 3);
    }

    [Fact]
    public void AnOffset_MovesItAlongTheWire_AroundACorner()
    {
        var @default = WireLabels.DefaultDistance(Z);
        Assert.Equal(70, @default); // 10 up to the corner, 40 up, then half of the last 40

        var (_, vertical, bounds) = WireLabels.Place(Z, -40, "14", 2);

        Assert.True(vertical); // 30 along: on the vertical segment
        Assert.Equal(20, (bounds.MinY + bounds.MaxY) / 2, 3);
    }

    [Fact]
    public void AnOffsetPastAnEnd_StaysOnTheWire()
    {
        var (position, _, _) = WireLabels.Place(Z, 1000, "14", 2);

        Assert.Equal(41, position.Y);
    }

    [Fact]
    public void DistanceAlong_IsThePointNearestThePointer()
    {
        Assert.Equal(30, WireLabels.DistanceAlong(Z, new Point2(13, 20)), 3);
        Assert.Equal(90, WireLabels.DistanceAlong(Z, new Point2(100, 100)), 3);
    }

    private static ProjectDocument Doc(string colour = "RD", DrawingSettings? drawing = null)
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 40) }))
            .Run(new AddWire(NewWire(1, "14", new PinRef(D(1), "X1", "2"), new PinRef(D(2), "X1", "1")) with { Color = colour, CsaMm2 = 0.5 }))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
            }));
        return drawing is null ? doc : doc with { Settings = doc.Settings with { Drawing = drawing } };
    }

    private static Scene SceneOf(ProjectDocument doc) => SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

    [Fact]
    public void TheScene_HasTheNumber_UnlessItIsTurnedOff()
    {
        Assert.Equal("14", SceneOf(Doc()).Items.OfType<WireLabelRenderItem>().Single().Text);
        Assert.Empty(SceneOf(Doc(drawing: new DrawingSettings { ShowWireNumbers = false })).Items.OfType<WireLabelRenderItem>());
    }

    [Fact]
    public void TheSpecification_GoesBesideTheNumber()
    {
        var label = SceneOf(Doc(drawing: new DrawingSettings { ShowWireSpecs = true })).Items.OfType<WireLabelRenderItem>().Single();

        Assert.Equal("14 0.5 RD", label.Text);
    }

    [Fact]
    public void AWire_IsPlainUntilColoursAreOn()
    {
        Assert.Null(SceneOf(Doc()).Items.OfType<WireRenderItem>().Single().Colour);

        var wire = SceneOf(Doc("RD/YE", new DrawingSettings { ShowWireColours = true })).Items.OfType<WireRenderItem>().Single();

        Assert.NotNull(wire.Colour);
        Assert.NotNull(wire.Stripe);
    }

    [Fact]
    public void AColourTheTableLacks_IsAPlainWire()
    {
        var wire = SceneOf(Doc("NOPE", new DrawingSettings { ShowWireColours = true })).Items.OfType<WireRenderItem>().Single();

        Assert.Null(wire.Colour);
    }

    [Theory]
    [InlineData("RD", false)]
    [InlineData("WH", true)]
    public void AWireThePaperWouldHide_KeepsTheOrdinaryLine(string colour, bool hidden)
    {
        var doc = Doc(colour, new DrawingSettings { ShowWireColours = true, ShowWireNumbers = false });
        var scene = SceneOf(doc);
        var wire = scene.Items.OfType<WireRenderItem>().Single();
        var at = wire.Points[1];
        var viewport = new Viewport(at, 5, 100, 100);
        using var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        Renderer.DrawBase(canvas, viewport, new Scene([wire]));

        var pixels = Enumerable.Range(0, 100).SelectMany(x => Enumerable.Range(0, 100).Select(y => bitmap.GetPixel(x, y))).Where(p => p != SKColors.White).ToList();
        Assert.NotEmpty(pixels);
        Assert.Equal(hidden, pixels.All(p => p.Red == p.Green && p.Green == p.Blue || p.Blue > p.Red)); // the drawing's own colour, not red
    }

    [Fact]
    public void ANumber_IsDrawnUpright_AndAlong_WithoutFailing()
    {
        using var bitmap = new SKBitmap(200, 200);
        using var canvas = new SKCanvas(bitmap);
        var scene = new Scene(
        [
            new WireLabelRenderItem { Owner = EntityRef.Of(W(1)), Graphic = Gr(1), Bounds = new Rect2(0, 0, 5, 2), Position = new Point2(0, 0), Text = "14", HeightMm = 2 },
            new WireLabelRenderItem { Owner = EntityRef.Of(W(2)), Graphic = Gr(2), Bounds = new Rect2(0, 0, 2, 5), Position = new Point2(0, 0), Text = "15", HeightMm = 2, Vertical = true },
        ]);

        Renderer.DrawBase(canvas, new Viewport(Point2.Origin, 5, 200, 200), scene);
    }

    private static (SelectTool Tool, ToolContext Context, WireLabelRenderItem Label) Pressable()
    {
        var doc = Doc();
        var scene = SceneOf(doc);
        var state = new InteractionState(new Viewport(Point2.Origin, 5, 800, 600));
        return (new SelectTool(), new ToolContext { Document = doc, SheetId = S(1), Scene = scene, State = state }, scene.Items.OfType<WireLabelRenderItem>().Single());
    }

    private static Point2 Centre(Rect2 r) => new((r.MinX + r.MaxX) / 2, (r.MinY + r.MaxY) / 2);

    [Fact]
    public void DraggingTheNumber_StoresHowFarAlongTheWire()
    {
        var (tool, context, label) = Pressable();
        var wire = context.Scene.Items.OfType<WireRenderItem>().Single();
        var from = Centre(label.Bounds);
        var to = new Point2(wire.Points[1].X + 1, (wire.Points[1].Y + wire.Points[2].Y) / 2);

        tool.PointerDown(context, from);
        tool.PointerMove(context, to);
        Assert.Single(Assert.IsType<MoveGhost>(context.State.Moving).Boxes);
        tool.PointerUp(context, to);

        var command = Assert.IsType<SetExtensionData>(Assert.Single(context.Commands));
        Assert.Equal(EntityRef.Of(Gr(1)), command.Target);
        Assert.Equal(WireTexts.LabelOffsetKey, command.Key);
        var moved = context.Document.Run(command);
        Assert.NotEqual(0, WireTexts.LabelOffsetOf(moved.Sheets[S(1)].WireGraphics[Gr(1)]));
        Assert.Null(context.State.Moving);
    }

    [Fact]
    public void ClickingTheNumber_SelectsTheWire()
    {
        var (tool, context, label) = Pressable();
        var at = Centre(label.Bounds);

        tool.PointerDown(context, at);
        tool.PointerUp(context, at);

        Assert.Equal(EntityRef.Of(W(1)), Assert.Single(context.State.Selected));
        Assert.Empty(context.Commands);
    }

    [Theory]
    [InlineData("not a number")]
    [InlineData("{\"x\":1}")]
    public void AnOffsetOfAnotherShape_CountsAsNone(string json)
    {
        var graphic = new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(1), new("X1", "2")), End = new PinGraphicAnchor(Sym(2), new("X1", "1")) };

        Assert.Equal(0, WireTexts.LabelOffsetOf(graphic with { Ext = graphic.Ext.SetItem(WireTexts.LabelOffsetKey, json) }));
    }

    [Fact]
    public void DraggingOneDrawingsNumber_LeavesTheWiresOtherDrawingAlone()
    {
        var doc = Doc().Run(new AddWireGraphic(S(1), new WireGraphic
        {
            Id = Gr(2),
            WireId = W(1),
            Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
            End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
            Routing = WireRouting.Manual,
            Vertices = [new Point2(0, 80), new Point2(100, 80)],
        }));
        var scene = SceneOf(doc);
        var label = scene.Items.OfType<WireLabelRenderItem>().Single(l => l.Graphic == Gr(2));
        var context = new ToolContext { Document = doc, SheetId = S(1), Scene = scene, State = new InteractionState(new Viewport(Point2.Origin, 5, 800, 600)) };
        var tool = new SelectTool();
        var from = Centre(label.Bounds);
        var to = new Point2(from.X + 10, from.Y);

        tool.PointerDown(context, from);
        tool.PointerUp(context, to);

        var moved = doc.Run(Assert.IsType<SetExtensionData>(Assert.Single(context.Commands)));
        Assert.Equal(10, WireTexts.LabelOffsetOf(moved.Sheets[S(1)].WireGraphics[Gr(2)]), 3);
        Assert.Equal(0, WireTexts.LabelOffsetOf(moved.Sheets[S(1)].WireGraphics[Gr(1)]));
        Assert.Empty(moved.Wires[W(1)].Ext);
    }

    private static (SelectTool Tool, ToolContext Context, WireLabelRenderItem Label) StraightWire(double zoom)
    {
        var doc = Doc();
        Point2[] line = [new(0, 0), new(50, 0)];
        var (position, _, bounds) = WireLabels.Place(line, 0, "14", 2);
        var owner = EntityRef.Of(W(1));
        var label = new WireLabelRenderItem { Owner = owner, Graphic = Gr(1), Bounds = bounds, Position = position, Text = "14", HeightMm = 2 };
        var wire = new WireRenderItem { Owner = owner, Graphic = Gr(1), Bounds = new Rect2(0, 0, 50, 0), Points = ValueList.From(line) };
        var state = new InteractionState(new Viewport(new Point2(25, 0), zoom, 800, 600));
        return (new SelectTool(), new ToolContext { Document = doc, SheetId = S(1), Scene = new Scene([label, wire]), State = state }, label);
    }

    [Fact]
    public void AStraightWiresLine_DoesNotTakeThePressFromItsOwnNumber()
    {
        var (tool, context, label) = StraightWire(zoom: 3); // the pick reaches 1.33 mm, and the number starts 1 mm off the line
        var from = new Point2(Centre(label.Bounds).X, label.Bounds.MinY + 0.1);
        Assert.IsType<WireRenderItem>(SelectTool.HitTest(context.Scene, from, 3));

        tool.PointerDown(context, from);
        tool.PointerUp(context, new Point2(from.X + 10, from.Y));

        Assert.IsType<SetExtensionData>(Assert.Single(context.Commands));
    }

    [Fact]
    public void ANumberTooSmallToDraw_IsPaper()
    {
        const double zoom = 0.5; // the pick reaches 8 mm: the press is further from the line than that
        var (tool, context, _) = StraightWire(zoom);
        var label = new WireLabelRenderItem { Owner = EntityRef.Of(W(1)), Graphic = Gr(1), Bounds = new Rect2(20, 20, 30, 22), Position = new Point2(20, 20), Text = "14", HeightMm = 2 };
        var wire = context.Scene.Items.OfType<WireRenderItem>().Single();
        var scene = new Scene([label, wire]);
        var hidden = new ToolContext { Document = context.Document, SheetId = S(1), Scene = scene, State = context.State };
        var from = new Point2(25, 21);
        Assert.Null(SelectTool.HitTest(scene, from, zoom));

        tool.PointerDown(hidden, from);
        tool.PointerUp(hidden, new Point2(from.X + 40, from.Y + 40));

        Assert.Empty(hidden.Commands);
        Assert.Empty(hidden.State.Selected);
    }

    [Fact]
    public void ANumber_ShowsTheMoveCursor()
    {
        var (tool, context, label) = StraightWire(zoom: 5);

        tool.PointerMove(context, Centre(label.Bounds));
        Assert.True(tool.IsOverHandle);

        tool.PointerMove(context, new Point2(-100, -100));
        Assert.False(tool.IsOverHandle);
    }

    [Fact]
    public void ASlantedSegment_IsMeasuredAlongItsLength()
    {
        Point2[] slanted = [new(0, 0), new(30, 40)];

        Assert.Equal(25, WireLabels.DefaultDistance(slanted), 3);
        Assert.Equal(50, WireLabels.DistanceAlong(slanted, new Point2(30, 40)), 3);
    }

    [Fact]
    public void ASegmentOfNoLength_IsNotTheLongestHorizontalOne()
    {
        Point2[] doubled = [new(0, 0), new(0, 0), new(0, 40)];

        Assert.Equal(20, WireLabels.DefaultDistance(doubled), 3);
    }

    [Fact]
    public void AStripe_ShowsEvenOnABaseThePaperWouldHide()
    {
        var doc = Doc("WH/RD", new DrawingSettings { ShowWireColours = true, ShowWireNumbers = false });
        var wire = SceneOf(doc).Items.OfType<WireRenderItem>().Single();
        var viewport = new Viewport(wire.Points[1], 5, 100, 100);
        using var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        Renderer.DrawBase(canvas, viewport, new Scene([wire]));

        Assert.Contains(Enumerable.Range(0, 100).SelectMany(x => Enumerable.Range(0, 100).Select(y => bitmap.GetPixel(x, y))), p => p.Red > 150 && p.Green < 80 && p.Blue < 80);
    }

    [Fact]
    public void ASelectedWiresNumber_GetsNoBoxOfItsOwn()
    {
        using var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        var owner = EntityRef.Of(W(1));
        var label = new WireLabelRenderItem { Owner = owner, Graphic = Gr(1), Bounds = new Rect2(-5, -2, 5, 2), Position = new Point2(-5, -2), Text = "14", HeightMm = 2 };

        Renderer.DrawOverlay(canvas, new Viewport(Point2.Origin, 5, 100, 100), new Scene([label]), new HashSet<EntityRef> { owner });

        Assert.All(Enumerable.Range(0, 100).SelectMany(x => Enumerable.Range(0, 100).Select(y => bitmap.GetPixel(x, y))), p => Assert.Equal(SKColors.White, p));
    }
}
