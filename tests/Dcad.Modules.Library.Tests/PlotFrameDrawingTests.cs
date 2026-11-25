// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>
/// ADR 0022 D2b: the plot frame editor as the first host of the drawing kit - elements drawn, picked, moved and changed as named steps of
/// the frame's session, the frame's rules (on the paper, title blocks locked, read-only), the Properties of the selected element with
/// its field picker, and the canvas keys of the adapter.
/// </summary>
public sealed class PlotFrameDrawingTests
{
    private const double Near = 0.5;
    private static readonly PlotFrameTarget Mine = new("user.local", "My library");

    /// <summary>The shipped A3 frame (one ISO title block in the lower right corner) with a line and a text of its own.</summary>
    private static PlotFrame A3() => PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with
    {
        Id = "acme/a3",
        Elements =
        [
            new LineElement { Id = "rule", X1 = 30, Y1 = 100, X2 = 130, Y2 = 100, Pen = FramePen.Heavy },
            new TextElement { Id = "name", X = 30, Y = 120, Text = "{Project.Name}", HeightMm = 5, Anchor = TextAnchor.BottomLeft, Role = PenRole.Caption },
        ],
    };

    private static PlotFrameEditorViewModel Editor(FrameEditSession session) => new(new TestHost(Samples.Service()), session, "en");

    private static void Click(DrawingController drawing, Point2 at)
    {
        drawing.Press(at, ToolModifiers.None, Near);
        drawing.Release(at, ToolModifiers.None);
    }

    [Fact]
    public void ALineDrawnOnThePage_IsAnElementOfTheFrame_AndOneUndoStep()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);

        editor.UseToolCommand.Execute(DrawTools.Line);
        Assert.True(editor.IsLineTool);
        editor.Drawing.Press(new Point2(50, 50), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(80.2, 50.1), ToolModifiers.None, Near);

        var line = Assert.IsType<LineElement>(session.State.Elements[^1]);
        Assert.Equal((50.0, 50.0, 80.0, 50.0), (line.X1, line.Y1, line.X2, line.Y2)); // on the frame's 1 mm grid
        Assert.Equal("e3", line.Id);
        Assert.Equal(DrawingStrings.Format(DrawingStrings.StepAdd, DrawingStrings.ShapeLine), session.UndoDescription);

        session.Undo();
        Assert.Equal(2, session.State.Elements.Count);
    }

    [Fact]
    public void AMovedElement_KeepsItsPenColourAndExpression_AndTheSelectionFollowsTheUndo()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);

        Click(editor.Drawing, new Point2(32, 121)); // on the letters of the text
        Assert.Equal(["name"], editor.Drawing.Selection);
        editor.Drawing.Nudge(new Point2(10, 0));

        var text = Assert.IsType<TextElement>(session.State.Elements.Single(e => e.Id == "name"));
        Assert.Equal((40.0, 120.0, "{Project.Name}", PenRole.Caption), (text.X, text.Y, text.Text, text.Role));

        Click(editor.Drawing, new Point2(80, 100));
        editor.Drawing.Turn();
        var turned = Assert.IsType<LineElement>(session.State.Elements.Single(e => e.Id == "rule"));
        Assert.Equal(FramePen.Heavy, turned.Pen);
        Assert.Equal(turned.X1, turned.X2, 6); // now upright

        session.Undo();
        session.Undo();
        Assert.Equal(A3().Elements, session.State.Elements);
        Assert.Equal(["rule"], editor.Drawing.Selection); // the element is still there, so it stays selected
    }

    [Fact]
    public void AnElement_MayNotLeaveThePaper_AndTheEditorSaysWhy()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        Click(editor.Drawing, new Point2(80, 100));

        editor.Drawing.Nudge(new Point2(-40, 0)); // the line would start at x = -10

        Assert.Equal(A3().Elements, session.State.Elements);
        Assert.False(session.CanUndo);
        Assert.Equal(PlotFrameStrings.OutsidePaper, editor.Hint);
    }

    [Fact]
    public void ATitleBlock_IsPickedAndNamed_ButNotChangedOnThePage()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        var block = session.State.BoundsOf(session.State.TitleBlocks[0]);

        Click(editor.Drawing, new Point2(block.MinX, (block.MinY + block.MaxY) / 2)); // on its left edge
        Assert.Equal([FrameDrawing.PlacementPrefix + "0"], editor.Drawing.Selection);
        Assert.Equal(PlotFrameStrings.SectionTitleBlock, editor.Element?.Title);

        editor.Drawing.Delete();
        Assert.Single(session.State.TitleBlocks);
        Assert.False(session.CanUndo);
        Assert.Equal(DrawingStrings.NoteLocked, editor.Hint);
    }

    [Fact]
    public void ATextTool_PutsATextThatIsSelected_AndItsWordsAreTypedWithTheFieldPicker()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        editor.UseToolCommand.Execute(DrawTools.Text);

        editor.Drawing.Press(new Point2(60, 60), ToolModifiers.None, Near);

        var id = Assert.Single(editor.Drawing.Selection);
        Assert.Equal(PlotFrameStrings.NewText, Assert.IsType<TextElement>(session.State.Elements.Single(e => e.Id == id)).Text);
        var text = editor.Element!.Fields.Single(f => f.Key == "text");
        text.Value = "Drawn by ";
        text.Commit();
        var insert = editor.Element.Fields.Single(f => f.Key == "insert");
        Assert.Contains("{Sheet.DrawnBy}", insert.Choices);
        insert.Value = "{Sheet.DrawnBy}"; // a choice commits when it is chosen

        Assert.Equal("Drawn by {Sheet.DrawnBy}", Assert.IsType<TextElement>(session.State.Elements.Single(e => e.Id == id)).Text);
        Assert.Equal(string.Empty, insert.Value); // the picker reads empty again
    }

    [Fact]
    public void TheFieldsOfASelectedElement_EditIt_AndAnotherSelectionShowsItsOwn()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        Click(editor.Drawing, new Point2(80, 100));

        Assert.Equal(PlotFrameStrings.SectionLine, editor.Element?.Title);
        var width = editor.Element!.Fields.Single(f => f.Key == "lineWidth");
        Assert.Equal("0.5", width.Value);
        width.Value = "0.7";
        width.Commit();
        Assert.Equal(0.7, Assert.IsType<LineElement>(session.State.Elements.Single(e => e.Id == "rule")).Pen.WidthMm);

        width.Value = "40";
        width.Commit();
        Assert.NotNull(width.Error); // out of range: no edit

        editor.Drawing.Escape();
        Assert.Null(editor.Element);
    }

    [Fact]
    public void AReadOnlyFrame_OffersNoTool_AndTakesNoChange()
    {
        var session = new FrameEditSession(A3(), Mine, readOnly: true);
        var editor = Editor(session);

        Assert.False(editor.Drawing.SetTool(DrawTools.Line));
        Click(editor.Drawing, new Point2(80, 100));
        Assert.Equal(["rule"], editor.Drawing.Selection);
        editor.Drawing.Delete();
        Assert.Equal(2, session.State.Elements.Count);
    }

    [Fact]
    public void TheCanvasKeys_ArmTheFramesTools_AndActOnTheSelection()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);

        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.B, KeyModifiers.None));
        Assert.True(editor.IsRectangleTool);
        Assert.False(DrawingCanvasBinding.Key(editor.Drawing, Key.C, KeyModifiers.None)); // a frame has no circles yet
        editor.Drawing.Escape();

        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.A, KeyModifiers.Control));
        DrawingCanvasBinding.Show(editor.Drawing, editor.Interaction);
        Assert.Equal(3, editor.Interaction.Outlines?.Count); // the title block, the line and the text
        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.Delete, KeyModifiers.None));
        Assert.Empty(session.State.Elements);
        Assert.Single(session.State.TitleBlocks); // locked, so it stays
    }
}
