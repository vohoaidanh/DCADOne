// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 d: the drawing tools as state machines (D-90) and the editor's select, drag, R, M, Del
/// (CE-10…CE-12); every finished shape or change is one undo step.</summary>
public sealed class DrawingToolsTests
{
    private const ToolModifiers None = ToolModifiers.None;

    /// <summary>A part with one own, empty drawing (as after *Draw it*).</summary>
    private static PartEditorViewModel DrawingEditor()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var part = Samples.Part("user/valve", "SV-12", "ACME", ProductGroupId.Actuator, source: "user.local");
        var session = new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local"), isNew: true);
        session.Apply(FunctionEdits.DrawNew("symbol", FunctionEdits.OwnSymbolId(part, "symbol"), "Valve"));
        return new PartEditorViewModel(host, session);
    }

    private static LibrarySymbol Drawing(PartEditorViewModel editor) => editor.CurrentFunction!.Symbol!;

    private static void Click(PartEditorViewModel editor, double x, double y, ToolModifiers modifiers = None, int clicks = 1)
    {
        editor.PointerPressed(new Point2(x, y), modifiers, clicks, 0.5);
        editor.PointerReleased(new Point2(x, y), modifiers);
    }

    [Fact]
    public void Line_TwoClicks_OnTheGraphicsGrid_AndShiftKeeps45Degrees()
    {
        var line = DrawTools.Create(DrawTools.Line)!;

        Assert.Null(line.Press(new Point2(0.1, 0.2), None));
        Assert.True(line.IsBusy);
        var straight = line.Press(new Point2(10.3, 0.4), None);
        Assert.Equal(new LinePrimitive(new Point2(0, 0), new Point2(10, 0)), straight?.Shape);

        line.Press(new Point2(0, 0), None);
        var diagonal = (LinePrimitive)line.Press(new Point2(10, 9), ToolModifiers.Shift)!.Shape!;
        Assert.Equal(diagonal.To.X, diagonal.To.Y, 6);
    }

    [Fact]
    public void Polyline_ClicksPoints_BackspaceRemovesOne_CCloses()
    {
        var polyline = DrawTools.Create(DrawTools.Polyline)!;
        foreach (var (x, y) in new[] { (0.0, 0.0), (10.0, 0.0), (20.0, 20.0), (10.0, 10.0) })
        {
            polyline.Press(new Point2(x, y), None);
        }

        polyline.Key(ToolKey.Backspace);
        var shape = Assert.IsType<PolylinePrimitive>(polyline.Key(ToolKey.Close)?.Shape);

        Assert.True(shape.Closed);
        Assert.Equal(3, shape.Points.Count);
        Assert.False(polyline.IsBusy);
    }

    [Fact]
    public void Arc_ThroughThreePoints_GoesTheWayOfTheThird()
    {
        var arc = DrawTools.Create(DrawTools.Arc)!;
        arc.Press(new Point2(10, 0), None);
        arc.Press(new Point2(-10, 0), None);

        var shape = Assert.IsType<ArcPrimitive>(arc.Press(new Point2(0, -10), None)?.Shape);

        Assert.Equal(new Point2(0, 0), shape.Center);
        Assert.Equal(10, shape.Radius, 6);
        Assert.Equal(0, shape.StartAngleDeg, 6);
        Assert.Equal(-180, shape.SweepAngleDeg, 6); // below: clockwise from the start
    }

    [Fact]
    public void ARectangleDrawnInTheEditor_IsOneUndoStep_AndTheToolStaysArmed()
    {
        var editor = DrawingEditor();
        editor.SetTool(DrawTools.Rectangle);

        Click(editor, -5, -2.5);
        Click(editor, 5, 2.5);

        Assert.IsType<RectanglePrimitive>(Assert.Single(Drawing(editor).Graphics));
        Assert.Equal(DrawTools.Rectangle, editor.ActiveTool);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.StepAddShape, LibraryStrings.ShapeRectangle), editor.UndoDescription);
        editor.Undo();
        Assert.Empty(Drawing(editor).Graphics);
    }

    [Fact]
    public void Letters_ArmTools_EscLeavesAShapeThenTheTool_EnterRepeatsTheLastTool()
    {
        var editor = DrawingEditor();

        Assert.True(editor.KeyPressed("C", None));
        Assert.Equal(DrawTools.Circle, editor.ActiveTool);
        editor.PointerPressed(new Point2(0, 0), None, 1, 0.5);
        editor.Cancel();
        Assert.Equal(DrawTools.Circle, editor.ActiveTool); // the shape went, the tool stays
        editor.Cancel();
        Assert.Equal(PartEditorViewModel.SelectTool, editor.ActiveTool);
        Assert.True(editor.KeyPressed("W", None)); // a page's letter is swallowed, not run
        editor.KeyPressed("Enter", None);
        Assert.Equal(DrawTools.Circle, editor.ActiveTool);
    }

    [Fact]
    public void ADrawingThePartDoesNotOwn_IsCopiedByTheFirstEdit_InOneUndoStep()
    {
        var library = Samples.Service();
        var lamp = new LibrarySymbol { Id = SymbolRef.Parse("dcad.iec/lamp"), SourceLibrary = "dcad.base", Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left)] };
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [lamp]);
        var host = new TestHost(library);
        var part = Samples.Part("user/lamp", "L1", "ACME", ProductGroupId.Lamp, source: "user.local");
        var session = new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local"));
        session.Apply(FunctionEdits.UseSymbol("lamp", lamp));
        var editor = new PartEditorViewModel(host, session);

        var notices = new List<string>();
        editor.CopiedOnWrite += (_, text) => notices.Add(text);

        editor.SetTool(DrawTools.Line); // D-96: the tools are not refused
        Assert.Equal(DrawTools.Line, editor.ActiveTool);
        Click(editor, -5, 5);
        Click(editor, 5, 5);

        var own = editor.CurrentFunction!;
        Assert.Equal(DrawingSource.Own, own.Source);
        Assert.NotEqual(lamp.Id, own.SymbolId);
        Assert.Contains(own.Symbol!.Graphics, g => g is LinePrimitive);
        Assert.Equal(["1"], own.Symbol.Pins.Select(p => p.Id)); // the copy keeps the drawing's pins
        Assert.Single(notices);
        Assert.True(editor.HasNotice);
        Assert.Empty(library.Catalog.Symbols.Single(s => s.Id == lamp.Id).Graphics); // the library's is untouched

        editor.UndoNoticeCommand.Execute(null); // one step takes back the line and the copy
        Assert.Equal(lamp.Id, editor.CurrentFunction!.SymbolId);
        Assert.False(editor.HasNotice);
    }

    [Fact]
    public void ThePalette_ArmsATool_ShowsItPressed_AndVGoesBackToSelect()
    {
        var editor = DrawingEditor();
        var rect = editor.Palette.Single(t => t.Key == "B"); // D-95

        editor.UseToolCommand.Execute(rect);

        Assert.Equal(DrawTools.Rectangle, editor.ActiveTool);
        Assert.Equal([rect], editor.Palette.Where(t => t.IsActive));
        editor.KeyPressed("V", None);
        Assert.Equal(PartEditorViewModel.SelectTool, editor.ActiveTool);
        Assert.True(editor.Palette.Single(t => t.Key == "V").IsActive);
        Assert.All(editor.Palette, t => Assert.False(string.IsNullOrEmpty(t.Label)));
    }

    [Fact]
    public void AShapeIsSelectedByAClick_DraggedOnTheGrid_AsOneStep()
    {
        var editor = DrawingEditor();
        editor.SetTool(DrawTools.Line);
        Click(editor, 0, 0);
        Click(editor, 10, 0);
        editor.SetTool(PartEditorViewModel.SelectTool);

        editor.PointerPressed(new Point2(5, 0), None, 1, 0.5);
        Assert.Equal(SelectionKind.Drawing, editor.Selection.Kind);
        Assert.Contains(0, editor.SelectedItems.Primitives);
        editor.PointerMoved(new Point2(7.6, 2.4), None);
        editor.PointerReleased(new Point2(7.6, 2.4), None);

        Assert.Equal(new LinePrimitive(new Point2(2.5, 2.5), new Point2(12.5, 2.5)), Drawing(editor).Graphics[0] with { Style = null, Pin = null });
        Assert.Equal(LibraryStrings.Format(LibraryStrings.StepMoveItems, "1"), editor.UndoDescription);
    }

    /// <summary>ADR 0022 D4: the editor draws on the shared controller, so a selected graphic shows its grips and a grip dragged
    /// reshapes it in one step; a connection point and a property text have none (a pin keeps its stub).</summary>
    [Fact]
    public void ASelectedGraphic_IsReshapedByAGrip_AsOneStep_APinHasNoGrips()
    {
        var editor = DrawingEditor();
        editor.SetTool(DrawTools.Line);
        Click(editor, 0, 0);
        Click(editor, 10, 0);
        editor.SetTool(PartEditorViewModel.SelectTool);
        Click(editor, 5, 0);
        Assert.Contains(new Point2(10, 0), editor.Interaction.Grips ?? []);

        editor.PointerPressed(new Point2(10, 0), None, 1, 0.5);
        editor.PointerMoved(new Point2(15.1, 4.9), None);
        editor.PointerReleased(new Point2(15.1, 4.9), None);

        Assert.Equal(new LinePrimitive(new Point2(0, 0), new Point2(15, 5)), Drawing(editor).Graphics[0] with { Style = null, Pin = null });
        editor.Undo();
        Assert.Equal(new LinePrimitive(new Point2(0, 0), new Point2(10, 0)), Drawing(editor).Graphics[0] with { Style = null, Pin = null });

        editor.Session.Apply(FunctionEdits.ChangeSymbol("pin", Drawing(editor), s => s with { Pins = [new LibrarySymbolPin("1", new Point2(-10, 0), Direction.Left)] }));
        Click(editor, -10, 0);
        Assert.Equal(["1"], editor.SelectedItems.Pins);
        Assert.Empty(editor.Interaction.Grips ?? []);
    }

    /// <summary>CR-35 step 6d: a length typed while drawing a line in the component editor, then Enter; Esc drops what is typed first.</summary>
    [Fact]
    public void ALineEnd_IsTyped_AsALengthAtAnAngle()
    {
        var editor = DrawingEditor();
        editor.SetTool(DrawTools.Line);
        Click(editor, 0, 0);
        foreach (var c in "8.4<90")
        {
            Assert.True(editor.TypeChar(c));
        }

        Assert.Contains("8.4<90", editor.Prompt, StringComparison.Ordinal);
        Assert.True(editor.KeyPressed("Enter", None));

        Assert.Equal(new LinePrimitive(new Point2(0, 0), new Point2(0, 8.4)), Drawing(editor).Graphics[^1] with { Style = null, Pin = null });

        Click(editor, 5, 5);
        editor.TypeChar('3');
        var drawing = editor.Prompt;
        editor.Cancel();
        Assert.NotEqual(drawing, editor.Prompt); // what is typed went
        Assert.Equal(DrawTools.Line, editor.ActiveTool); // the line is still being drawn
        editor.Cancel();
        Assert.Equal(DrawTools.Line, editor.ActiveTool); // then the line went; the tool stays armed
    }

    [Fact]
    public void AWindowFromLeftToRight_TakesWhatIsInside_RightToLeft_WhatItCrosses()
    {
        var editor = DrawingEditor();
        editor.SetTool(DrawTools.Line);
        Click(editor, 0, 0);
        Click(editor, 10, 0);
        Click(editor, 20, 0);
        Click(editor, 40, 0);
        editor.SetTool(PartEditorViewModel.SelectTool);

        editor.PointerPressed(new Point2(-2, -2), None, 1, 0.5);
        editor.PointerMoved(new Point2(25, 2), None);
        editor.PointerReleased(new Point2(25, 2), None);
        Assert.Equal([0], editor.SelectedItems.Primitives);

        editor.PointerPressed(new Point2(25, 2), None, 1, 0.5);
        editor.PointerReleased(new Point2(5, -2), None);
        Assert.Equal(2, editor.SelectedItems.Primitives.Count);
    }

    [Fact]
    public void RTurnsTheSelection_AboutItsCentre_APinTurnsItsDirectionToo()
    {
        var editor = DrawingEditor();
        var symbol = Drawing(editor);
        editor.Session.Apply(FunctionEdits.ChangeSymbol("pins", symbol, s => s with
        {
            Pins = [new LibrarySymbolPin("1", new Point2(-10, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(10, 0), Direction.Right)],
        }));
        editor.KeyPressed("CtrlA", None);

        editor.KeyPressed("R", None);

        var pins = Drawing(editor).Pins;
        Assert.Equal((new Point2(0, -10), Direction.Down), (pins[0].Position, pins[0].Outward));
        Assert.Equal((new Point2(0, 10), Direction.Up), (pins[1].Position, pins[1].Outward));
    }

    [Fact]
    public void DeletingAConnectionPoint_TakesItsMapEntry_ThePartPinStays()
    {
        var editor = DrawingEditor();
        var symbol = Drawing(editor);
        editor.Session.Apply(new ComponentEdit("pin", d =>
        {
            var withPin = FunctionEdits.ChangeSymbol("pin", symbol, s => s with { Pins = [new LibrarySymbolPin("1", new Point2(-10, 0), Direction.Left)] }).Apply(d);
            return FunctionEdits.AutoMap("symbol", withPin.Symbols[symbol.Id]).Apply(withPin);
        }));
        Assert.Single(editor.Session.Draft.Functions[0].Points);

        editor.CanvasClicked(new Point2(-10, 0), 0.5);
        Assert.Equal(new LocalPinRef("P", "1"), editor.Selection.Pin);
        editor.KeyPressed("Delete", None);

        Assert.Empty(Drawing(editor).Pins);
        Assert.Empty(editor.Session.Draft.Functions[0].Points);
        Assert.Equal(2, editor.Session.Draft.ConnectionPoints[0].Pins.Count);
    }

    [Fact]
    public void TheLineStyle_OfTheSelectedGraphics_IsOneStep()
    {
        var editor = DrawingEditor();
        editor.SetTool(DrawTools.Rectangle);
        Click(editor, 0, 0);
        Click(editor, 10, 5);
        editor.SetTool(PartEditorViewModel.SelectTool);
        editor.CanvasClicked(new Point2(0, 2.5), 0.5);

        var section = Assert.IsType<GraphicSection>(editor.VisibleSections[0]);
        section.StyleFields.Single(f => f.Key == "width").Value = "0.5";

        Assert.Equal(0.5, Drawing(editor).Graphics[0].Style?.StrokeWidthMm);
        Assert.Equal(4, section.Geometry.Count); // a rectangle: two corners
    }
}
