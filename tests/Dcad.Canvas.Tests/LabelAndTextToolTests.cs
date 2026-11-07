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

/// <summary>M5-T7: LABEL, TEXT and symbol-choice placement tools, and the wire hit test LABEL relies on.</summary>
public sealed class LabelAndTextToolTests
{
    /// <summary>Two lamps joined by one wire drawn straight along y = 5 from x = 0 to x = 100.</summary>
    private static ToolContext ContextWithAWire()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
                Routing = WireRouting.Manual,
            }));
        var sheet = doc.Sheets[S(1)];
        return new ToolContext
        {
            Document = doc,
            SheetId = sheet.Id,
            Scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog),
            State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)),
        };
    }

    [Fact]
    public void WireHitTest_FindsTheWire_AndTheNearestPointOnIt()
    {
        var context = ContextWithAWire();

        var hit = WireHitTest.Nearest(context.Scene, new Point2(50, 8), context.State.Viewport);

        Assert.Equal(W(1), hit?.Wire);
        Assert.Equal(new Point2(50, 0), hit?.PointOnWire);
    }

    [Fact]
    public void WireHitTest_MissesBeyondTheScreenTolerance()
    {
        var context = ContextWithAWire();

        Assert.Null(WireHitTest.Nearest(context.Scene, new Point2(50, 30), context.State.Viewport));
    }

    [Fact]
    public void Label_ClickOnAWire_AttachesALabelThere()
    {
        var context = ContextWithAWire();
        var tool = new PlaceLabelTool("HEADLAMP", () => new SignalLabelId(G(1)));

        tool.PointerDown(context, new Point2(50, 6));

        var add = Assert.IsType<AddLabel>(Assert.Single(context.Commands));
        Assert.Equal("HEADLAMP", add.Label.SignalName);
        Assert.Equal(W(1), add.Label.AttachedWireId);
        Assert.Equal(new Point2(50, 0), add.Label.Position);
    }

    [Fact]
    public void Label_ClickAwayFromAnyWire_DoesNothing()
    {
        var context = ContextWithAWire();

        new PlaceLabelTool("HEADLAMP", () => new SignalLabelId(G(1))).PointerDown(context, new Point2(50, 60));

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void Text_IsPlacedAtTheSnappedPoint()
    {
        var context = ContextWithAWire();
        context.State.Snap = new SnapResult(new Point2(20, 40), SnapKind.Grid, null);

        var tool = new PlaceTextTool("Note", () => new TextNoteId(G(2)));
        tool.PointerMove(context, new Point2(20.4, 39.8));
        Assert.NotNull(context.State.GhostText);
        Assert.Equal("Note", context.State.GhostText.Text);
        Assert.Equal(new Point2(20, 40), context.State.GhostText.Position);

        tool.PointerDown(context, new Point2(20.4, 39.8));

        var add = Assert.IsType<AddText>(Assert.Single(context.Commands));
        Assert.Equal("Note", add.Note.Text);
        Assert.Equal(new Point2(20, 40), add.Note.Position);
        Assert.Null(context.State.GhostText);
    }

    [Fact]
    public void PlaceSymbol_WithASymbolId_PlacesThatSymbolOfThePart()
    {
        var context = ContextWithAWire();

        new PlaceSymbolTool(D(1), () => Sym(5), symbolId: "coil").PointerDown(context, new Point2(10, 10));

        Assert.Equal("coil", Assert.IsType<PlaceSymbol>(Assert.Single(context.Commands)).Symbol.SymbolId);
    }

    [Fact]
    public void Text_Rotate_RotatesGhostAndPlacedNote()
    {
        var context = ContextWithAWire();
        var tool = new PlaceTextTool("Note", () => new TextNoteId(G(2)));

        tool.PointerMove(context, new Point2(20, 40));
        Assert.Equal(Rotation.R0, context.State.GhostText!.Rotation);

        tool.Rotate(context);
        Assert.Equal(Rotation.R90, tool.Rotation);
        Assert.Equal(Rotation.R90, context.State.GhostText!.Rotation);

        tool.PointerDown(context, new Point2(20, 40));
        var add = Assert.IsType<AddText>(Assert.Single(context.Commands));
        Assert.Equal(Rotation.R90, add.Note.Rotation);
    }

    [Fact]
    public void Label_Rotate_RotatesGhostAndPlacedLabel()
    {
        var context = ContextWithAWire();
        var tool = new PlaceLabelTool("HEADLAMP", () => new SignalLabelId(G(1)));

        tool.PointerMove(context, new Point2(50, 6));
        Assert.Equal(Rotation.R0, context.State.GhostText!.Rotation);

        tool.Rotate(context);
        Assert.Equal(Rotation.R90, tool.Rotation);
        Assert.Equal(Rotation.R90, context.State.GhostText!.Rotation);

        tool.PointerDown(context, new Point2(50, 6));
        var add = Assert.IsType<AddLabel>(Assert.Single(context.Commands));
        Assert.Equal(Rotation.R90, add.Label.Rotation);
    }
}
