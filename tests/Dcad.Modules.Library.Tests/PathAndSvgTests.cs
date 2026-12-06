// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 h: paths are geometry the editor can move, turn, mirror and hit (PathGeometry), SVG import
/// (SD-10) and graphics inserted from a symbol (CE-10 Insert).</summary>
public sealed class PathAndSvgTests
{
    [Fact]
    public void Parse_MakesEveryCommandAbsolute_AndWriteGivesItBack()
    {
        var segments = PathGeometry.Parse("m 1 1 h 4 v 2 l -1,1 c 1 0 2 1 2 2 s 1 2 2 2 q 1 1 2 0 t 2 0 a 1 1 0 0 1 2 0 z")!;

        Assert.Equal("M 1 1 L 5 1 L 5 3 L 4 4 C 5 4 6 5 6 6 C 6 7 7 8 8 8 Q 9 9 10 8 Q 11 7 12 8 A 1 1 0 0 1 14 8 Z", PathGeometry.Write(segments));
        Assert.Null(PathGeometry.Parse("M 1 x"));
        Assert.Null(PathGeometry.Parse("10 10"));
    }

    [Fact]
    public void Transform_MovesPoints_AndAMirrorFlipsAnArcsSweep_AQuarterTurnItsAxis()
    {
        const string Arc = "M 0 0 A 5 3 10 0 1 10 0";

        Assert.Equal("M 2 1 A 5 3 10 0 1 12 1", PathGeometry.Transform(Arc, p => p + new Point2(2, 1)));
        Assert.Equal("M 0 0 A 5 3 350 0 0 -10 0", PathGeometry.Transform(Arc, p => new Point2(-p.X, p.Y), flips: true));
        Assert.Equal("M 0 0 A 5 3 100 0 1 0 10", PathGeometry.Transform(Arc, p => new Point2(-p.Y, p.X), turnDeg: 90));
        Assert.Equal("M 0 0 A 10 6 10 0 1 20 0", PathGeometry.Transform(Arc, p => new Point2(p.X * 2, p.Y * 2), scale: 2));
    }

    [Fact]
    public void Sample_FollowsTheArc_SoTheBoxAndTheHitTestAreTheCurves()
    {
        // A half circle of radius 5 from (0,0) to (10,0), sweeping through (5,-5) (sweep flag 1 in Y-up maths).
        var points = PathGeometry.Sample("M 0 0 A 5 5 0 0 1 10 0");

        Assert.InRange(points.Min(p => p.Y), -5.01, -4.9);
        Assert.InRange(points.Max(p => p.X), 9.99, 10.01);
        Assert.True(PathGeometry.Distance("M 0 0 A 5 5 0 0 1 10 0", new Point2(5, -5)) < 0.2);
        Assert.True(PathGeometry.Distance("M 0 0 L 10 0", new Point2(5, 3)) is > 2.99 and < 3.01);
    }

    [Fact]
    public void ThePrimitiveGeometry_MovesTurnsAndMirrorsAPath()
    {
        var path = new PathPrimitive("M 0 0 L 10 0");

        Assert.Equal("M 1 2 L 11 2", ((PathPrimitive)PrimitiveGeometry.Move(path, new Point2(1, 2))).Data);
        Assert.Equal("M 0 0 L 0 10", ((PathPrimitive)PrimitiveGeometry.Turn(path, Point2.Origin)).Data);
        Assert.Equal("M 0 0 L -10 0", ((PathPrimitive)PrimitiveGeometry.Mirror(path, 0)).Data);
        Assert.Equal(new Rect2(0, 0, 10, 0), ComponentScene.BoundsOf(path));
    }

    private const string Drawing = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 50">
          <rect x="0" y="0" width="100" height="50" />
          <line x1="0" y1="50" x2="100" y2="0" />
          <circle cx="50" cy="25" r="10" />
          <path d="M 10 10 L 20 10" />
          <polygon points="0,0 10,0 5,5" transform="rotate(45)" />
          <defs><circle cx="0" cy="0" r="99" /></defs>
          <text x="1" y="1">ignored</text>
        </svg>
        """;

    [Fact]
    public void ImportSvg_ReadsTheShapes_ScaledToTheHeight_YFlipped_LowerLeftAtTheOrigin_SkippingTransforms()
    {
        var read = SvgImport.Read(Encoding.UTF8.GetBytes(Drawing), heightMm: 10);

        Assert.Null(read.Error);
        Assert.Equal(1, read.Skipped);
        Assert.Equal(4, read.Shapes.Count);
        Assert.Equal(new RectanglePrimitive(new Point2(0, 10), new Point2(20, 0)), read.Shapes[0]);
        Assert.Equal(new LinePrimitive(new Point2(0, 0), new Point2(20, 10)), read.Shapes[1]);
        Assert.Equal(new CirclePrimitive(new Point2(10, 5), 2), read.Shapes[2]);
        Assert.Equal("M 2 8 L 4 8", ((PathPrimitive)read.Shapes[3]).Data);
    }

    [Fact]
    public void ImportSvg_RefusesADtd_AnEntityBomb_AndAFileOver1Mb()
    {
        const string Bomb = """<?xml version="1.0"?><!DOCTYPE svg [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;&a;&a;">]><svg xmlns="http://www.w3.org/2000/svg"><text>&b;</text></svg>""";

        Assert.Equal(LibraryStrings.SvgInvalid, SvgImport.Read(Encoding.UTF8.GetBytes(Bomb), 10).Error);
        Assert.Equal(LibraryStrings.SvgTooLarge, SvgImport.Read(new byte[SvgImport.MaxBytes + 1], 10).Error);
        Assert.Equal(LibraryStrings.SvgInvalid, SvgImport.Read(Encoding.UTF8.GetBytes("<html/>"), 10).Error);
    }

    private static PartEditorViewModel OwnDrawing(out FakeLibraryService library)
    {
        library = Samples.Service();
        var host = new TestHost(library);
        var part = Samples.Part("acme/x", "X", "ACME", ProductGroupId.Actuator, source: "user.local");
        var session = new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local"), isNew: true);
        var editor = new PartEditorViewModel(host, session);
        editor.Run("drawnew");
        return editor;
    }

    [Fact]
    public void TheEditor_ImportsAnSvg_InOneStep_AndTheImportedPathMovesWithTheSelection()
    {
        var editor = OwnDrawing(out _);

        Assert.True(editor.ImportSvg(Encoding.UTF8.GetBytes(Drawing), 10));

        Assert.Equal(LibraryStrings.StepImportSvg, editor.UndoDescription);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.SvgImported, 4, 1), editor.Message);
        var symbol = editor.CurrentFunction!.Symbol!;
        editor.Session.Apply(SymbolEdits.Move(symbol, SymbolItems.Of(primitives: [3]), new Point2(1, 1)));
        Assert.Equal("M 3 9 L 5 9", ((PathPrimitive)editor.CurrentFunction!.Symbol!.Graphics[3]).Data);
        editor.Undo();
        editor.Undo();
        Assert.Empty(editor.CurrentFunction!.Symbol!.Graphics);
    }

    [Fact]
    public async Task InsertGraphicsFromASymbol_AddsItsGraphics_NotItsPinsOrTheirStubs()
    {
        var editor = OwnDrawing(out var library);
        var lamp = new LibrarySymbol
        {
            Id = SymbolRef.Parse("dcad.iec/lamp"),
            SourceLibrary = "dcad.base",
            Graphics = [new CirclePrimitive(Point2.Origin, 3), new LinePrimitive(new Point2(-5, 0), new Point2(-3, 0)) { Pin = "1" }],
            Pins = [new LibrarySymbolPin("1", new Point2(-5, 0), Direction.Left)],
        };
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [lamp]);
        editor.PickSymbol = symbols => Task.FromResult<LibrarySymbol?>(symbols.Single(s => s.Id == lamp.Id));

        await editor.InsertGraphicsFromSymbolAsync();

        var symbol = editor.CurrentFunction!.Symbol!;
        Assert.Equal([new CirclePrimitive(Point2.Origin, 3)], symbol.Graphics);
        Assert.Empty(symbol.Pins);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.StepInsertGraphics, "dcad.iec/lamp"), editor.UndoDescription);
    }
}
