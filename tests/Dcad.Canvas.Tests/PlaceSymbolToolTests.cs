// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using SkiaSharp;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>SY-17: the G1 table of the place symbol tool (symbols-devices.md section E).</summary>
public sealed class PlaceSymbolToolTests
{
    private static readonly SymbolDef Coil = new() { Id = "coil", Graphics = [new LinePrimitive(new Point2(0, 0), new Point2(5, 0))] };
    private static readonly SymbolDef Contact = new() { Id = "contact", Graphics = [new LinePrimitive(new Point2(0, 0), new Point2(0, 5))] };

    private static PlaceSymbolTool NewTool() => new(D(1), () => Sym(5), "coil")
    {
        Variants = ["coil", "contact"],
        Drawing = role => role == "coil" ? Coil : Contact,
    };

    private static ToolContext NewContext()
    {
        var document = Empty().Run(new AddSheet(NewSheet(1, 1)));
        return new ToolContext
        {
            Document = document,
            SheetId = S(1),
            Scene = new Scene([]),
            State = new InteractionState(new Viewport(Point2.Origin, 5, 200, 200)),
        };
    }

    private static PlaceSymbol Placed(ToolContext context) => Assert.IsType<PlaceSymbol>(Assert.Single(context.Commands));

    [Fact]
    public void Moving_ShowsAGhostAtTheSnappedPoint()
    {
        var context = NewContext();
        context.State.Snap = new SnapResult(new Point2(10, 20), SnapKind.Grid, null);

        NewTool().PointerMove(context, new Point2(11, 19));

        Assert.Equal(new GhostSymbol(Coil, new Point2(10, 20), Rotation.R0, false), context.State.Ghost);
        Assert.Null(context.State.ToolPreview);
    }

    [Fact]
    public void Clicking_PlacesTheVariantAsTurnedAndMirrored()
    {
        var context = NewContext();
        var tool = NewTool();
        tool.PointerMove(context, new Point2(1, 1));
        tool.Rotate(context);
        tool.Mirror(context);
        Assert.True(tool.NextVariant(context));

        tool.PointerDown(context, new Point2(1, 1));

        var symbol = Placed(context).Symbol;
        Assert.Equal(new Point2(1, 1), symbol.Position);
        Assert.Equal(D(1), symbol.DeviceId);
        Assert.Equal("contact", symbol.Function);
        Assert.Equal(Rotation.R90, symbol.Rotation);
        Assert.True(symbol.Mirrored);
    }

    [Fact]
    public void Clicking_PlacesAtTheSnappedPoint_NotThePointer()
    {
        var context = NewContext();
        context.State.Snap = new SnapResult(new Point2(50, 50), SnapKind.Grid, null);

        NewTool().PointerDown(context, new Point2(42, 17));

        Assert.Equal(new Point2(50, 50), Placed(context).Symbol.Position);
    }

    [Fact]
    public void ARoleWithNoDrawing_StillShowsWhereItGoes()
    {
        var context = NewContext();

        new PlaceSymbolTool(D(1), () => Sym(5), "nosuch") { Drawing = _ => null }.PointerMove(context, new Point2(1, 1));

        Assert.Null(context.State.Ghost);
        Assert.Equal([new Point2(1, 1)], context.State.ToolPreview);
    }

    [Fact]
    public void TheKeys_UpdateTheGhost()
    {
        var context = NewContext();
        var tool = NewTool();
        tool.PointerMove(context, new Point2(1, 1));

        tool.Rotate(context);
        Assert.Equal(Rotation.R90, context.State.Ghost!.Rotation);
        tool.Mirror(context);
        Assert.True(context.State.Ghost!.Mirrored);
        tool.NextVariant(context);
        Assert.Equal(Contact, context.State.Ghost!.Symbol);
    }

    [Fact]
    public void FourTurns_ComeBackAround()
    {
        var context = NewContext();
        var tool = NewTool();
        for (var i = 0; i < 4; i++)
        {
            tool.Rotate(context);
        }

        Assert.Equal(Rotation.R0, tool.Rotation);
    }

    [Fact]
    public void Tab_CyclesAndFailsWithOneRole()
    {
        var context = NewContext();
        var tool = NewTool();
        tool.NextVariant(context);
        Assert.Equal("contact", tool.Variant);
        tool.NextVariant(context);
        Assert.Equal("coil", tool.Variant);

        Assert.False(new PlaceSymbolTool(D(1), () => Sym(5)) { Variants = ["only"] }.NextVariant(context));
    }

    [Fact]
    public void Cancel_DropsTheGhost_AndWritesNothing()
    {
        var context = NewContext();
        var tool = NewTool();
        tool.PointerMove(context, new Point2(1, 1));

        tool.Cancel(context);

        Assert.Null(context.State.Ghost);
        Assert.Empty(context.Commands);
    }

    [Fact]
    public void AToolWithoutADrawing_ShowsTheOldMarker()
    {
        var context = NewContext();

        new PlaceSymbolTool(D(1), () => Sym(5)).PointerMove(context, new Point2(1, 1));

        Assert.Null(context.State.Ghost);
        Assert.Equal([new Point2(1, 1)], context.State.ToolPreview);
    }

    [Fact]
    public void Placing_ReplacesTheCommandOfAClick()
    {
        var context = NewContext();
        var tool = new PlaceSymbolTool(D(1), () => Sym(5)) { Placing = (sheet, symbol) => new PlaceSymbol(sheet, symbol with { Mirrored = true }) };

        tool.PointerDown(context, new Point2(1, 1));

        Assert.True(Placed(context).Symbol.Mirrored);
    }

    [Fact]
    public void TheGhost_IsDrawn()
    {
        using var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        Renderer.DrawInteraction(canvas, new Viewport(new Point2(0, 0), 5, 100, 100), InteractionFrame.Empty with { Ghost = new GhostSymbol(Coil, new Point2(0, 0), Rotation.R0, false) });

        Assert.Contains(bitmap.Pixels, p => p != SKColors.White);
    }

    [Fact]
    public void TheGhostsText_IsGhostToo()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(200, 200, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        var named = new SymbolDef { Id = "named", Graphics = [new TextPrimitive(new Point2(0, 0), "K1", 5)] };

        Renderer.DrawInteraction(canvas, new Viewport(new Point2(0, 0), 5, 200, 200), InteractionFrame.Empty with { Ghost = new GhostSymbol(named, new Point2(0, 0), Rotation.R0, false) });

        Assert.Contains(bitmap.Pixels, p => p.Alpha > 0);
        Assert.DoesNotContain(bitmap.Pixels, p => p.Alpha > 0x90);
    }

    [Fact]
    public void GridOnly_IgnoresThePinsAroundIt()
    {
        var engine = new SnapEngine { GridSpacingMm = 5 };

        Assert.Equal(new Point2(10, 5), engine.SnapToGridOnly(new Point2(11, 6))!.Value.WorldPoint);
        Assert.Null(new SnapEngine { SnapToGrid = false }.SnapToGridOnly(new Point2(1, 1)));
    }
}
