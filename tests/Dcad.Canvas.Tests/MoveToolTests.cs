// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T7: MoveTool (drags the current selection; MoveSymbols already carries attached wires along).</summary>
public sealed class MoveToolTests
{
    private static (ProjectDocument Doc, Sheet Sheet, Scene Scene) OneSymbol()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }));
        var sheet = doc.Sheets[S(1)];
        return (doc, sheet, SceneBuilder.Build(sheet, doc, TestParts.Catalog));
    }

    [Fact]
    public void Drag_WithASelectedSymbol_EmitsMoveSymbolsWithTheDraggedDelta()
    {
        var (doc, sheet, scene) = OneSymbol();
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        state.ReplaceSelection([RenderOwner.Of(Sym(1))]);
        var context = new ToolContext { Document = doc, SheetId = sheet.Id, Scene = scene, State = state };
        var tool = new MoveTool();

        tool.PointerDown(context, new Point2(5, 5));
        tool.PointerMove(context, new Point2(15, 5));
        tool.PointerUp(context, new Point2(25, 15));

        var move = Assert.IsType<MoveSymbols>(Assert.Single(context.Commands));
        Assert.Equal(sheet.Id, move.SheetId);
        Assert.Equal(Sym(1), Assert.Single(move.Symbols));
        Assert.Equal(new Point2(20, 10), move.Delta);
    }

    [Fact]
    public void Drag_WithAnActiveSnap_UsesTheSnappedPointInsteadOfTheRawCursor()
    {
        var (doc, sheet, scene) = OneSymbol();
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        state.ReplaceSelection([RenderOwner.Of(Sym(1))]);
        var context = new ToolContext { Document = doc, SheetId = sheet.Id, Scene = scene, State = state };
        var tool = new MoveTool();

        tool.PointerDown(context, new Point2(5, 5));
        state.Snap = new Dcad.Canvas.Interaction.SnapResult(new Point2(25, 15), Dcad.Canvas.Interaction.SnapKind.Grid, null);
        tool.PointerUp(context, new Point2(24.7, 14.6)); // raw cursor near, but the snap point should win

        var move = Assert.IsType<MoveSymbols>(Assert.Single(context.Commands));
        Assert.Equal(new Point2(20, 10), move.Delta);
    }

    [Fact]
    public void Drag_WithOrtho_IsConstrainedToItsDominantAxis()
    {
        var (doc, sheet, scene) = OneSymbol();
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        state.ReplaceSelection([RenderOwner.Of(Sym(1))]);
        var context = new ToolContext { Document = doc, SheetId = sheet.Id, Scene = scene, State = state };
        var tool = new MoveTool { Ortho = true };

        tool.PointerDown(context, new Point2(5, 5));
        tool.PointerUp(context, new Point2(25, 8));

        Assert.Equal(new Point2(20, 0), Assert.IsType<MoveSymbols>(Assert.Single(context.Commands)).Delta);
    }

    [Fact]
    public void Drag_WithNoSelection_EmitsNoCommand()
    {
        var (doc, sheet, scene) = OneSymbol();
        var context = new ToolContext { Document = doc, SheetId = sheet.Id, Scene = scene, State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)) };
        var tool = new MoveTool();

        tool.PointerDown(context, new Point2(5, 5));
        tool.PointerUp(context, new Point2(25, 15));

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void Drag_ThatEndsWhereItStarted_EmitsNoCommand()
    {
        var (doc, sheet, scene) = OneSymbol();
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        state.ReplaceSelection([RenderOwner.Of(Sym(1))]);
        var context = new ToolContext { Document = doc, SheetId = sheet.Id, Scene = scene, State = state };
        var tool = new MoveTool();

        tool.PointerDown(context, new Point2(5, 5));
        tool.PointerUp(context, new Point2(5, 5));

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void Cancel_DropsTheInProgressDrag()
    {
        var (doc, sheet, scene) = OneSymbol();
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        state.ReplaceSelection([RenderOwner.Of(Sym(1))]);
        var context = new ToolContext { Document = doc, SheetId = sheet.Id, Scene = scene, State = state };
        var tool = new MoveTool();

        tool.PointerDown(context, new Point2(5, 5));
        tool.Cancel(context);
        tool.PointerUp(context, new Point2(25, 15));

        Assert.Empty(context.Commands);
        Assert.Null(context.State.ToolPreview);
    }
}
