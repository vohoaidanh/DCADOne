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
        TitleBlocks = [new TitleBlockPlacement { Block = StandardTitleBlock.Create() }],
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithSnapOn_ALineStartsOnAnElementsEnd_OffTheGrid_AndTheDrawingAreasCornerIsATarget(bool snap)
    {
        var frame = A3() with { Elements = [new LineElement { Id = "rule", X1 = 30.4, Y1 = 60.3, X2 = 130, Y2 = 60.3 }] };
        var session = new FrameEditSession(frame, Mine);
        var editor = new PlotFrameEditorViewModel(new TestHost(Samples.Service()) { DrawingModes = new Dcad.Sdk.Ui.DrawingModes(true, snap, false) }, session, "en");
        var f = frame.Format;

        editor.UseToolCommand.Execute(DrawTools.Line);
        editor.Drawing.Press(new Point2(30.6, 60.1), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(f.DrawingLeftMm + 0.3, f.DrawingTopMm - 0.2), ToolModifiers.None, Near);

        var line = Assert.IsType<LineElement>(session.State.Elements[^1]);
        Assert.Equal(snap ? (30.4, 60.3) : (31.0, 60.0), (line.X1, line.Y1));
        Assert.Equal(snap ? (f.DrawingLeftMm, f.DrawingTopMm) : (Math.Round(f.DrawingLeftMm + 0.3), Math.Round(f.DrawingTopMm - 0.2)), (line.X2, line.Y2));
    }

    /// <summary>CR-35 step 6e: the modify commands of the frame editor, each one step of the frame's session.</summary>
    [Fact]
    public void CopyWithAStep_Align_Order_AndLock_AreStepsOfTheFrame()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        editor.Drawing.Select(["rule"]);
        Assert.True(editor.HasSelection);

        // The rows of a table: three copies of the rule, 5 mm apart downward, keeping their pen.
        (editor.CopyStepX, editor.CopyStepY, editor.CopyCount) = ("0", "-5", "3");
        editor.CopyWithStepCommand.Execute(null);
        var rules = session.State.Elements.OfType<LineElement>().ToList();
        Assert.Equal([100.0, 95.0, 90.0, 85.0], rules.Select(r => r.Y1));
        Assert.All(rules, r => Assert.Equal(FramePen.Heavy, r.Pen));
        Assert.Equal(3, editor.Drawing.Selection.Count);
        session.Undo();
        Assert.Single(session.State.Elements.OfType<LineElement>());

        editor.CopyCount = "none";
        editor.Drawing.Select(["rule"]);
        editor.CopyWithStepCommand.Execute(null);
        Assert.Equal(PlotFrameStrings.CopyStepInvalid, editor.Message);

        // Align the text's right edge with the rule's (the longer one stays).
        editor.Drawing.Select(["rule", "name"]);
        editor.AlignCommand.Execute(nameof(DrawingAlign.Right));
        Assert.Equal(130.0, Assert.IsType<LineElement>(session.State.Elements.Single(e => e.Id == "rule")).X2);
        var text = Assert.IsType<TextElement>(session.State.Elements.Single(e => e.Id == "name"));
        Assert.True(text.X > 30, "the text went right");
        Assert.Equal(120.0, text.Y);

        // Order: the rule over the text.
        editor.Drawing.Select(["rule"]);
        editor.BringToFrontCommand.Execute(null);
        Assert.Equal("rule", session.State.Elements[^1].Id);
        editor.SendToBackCommand.Execute(null);
        Assert.Equal("rule", session.State.Elements[0].Id);

        // Lock: kept in the frame, nothing moves it until it is unlocked.
        editor.LockCommand.Execute("true");
        Assert.True(session.State.Elements.Single(e => e.Id == "rule").Locked);
        editor.Drawing.Nudge(new Point2(5, 0));
        Assert.Equal(DrawingStrings.NoteLocked, editor.Drawing.Note);
        editor.LockCommand.Execute("false");
        Assert.False(session.State.Elements.Single(e => e.Id == "rule").Locked);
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
    public void ATitleBlock_IsDraggedOnThePage_ItsOffsetsFollow_AndItStaysInTheDrawingArea()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        var block = session.State.BoundsOf(session.State.TitleBlocks[0]);
        var id = FrameDrawing.PlacementPrefix + StandardTitleBlock.Id;

        var edge = new Point2(block.MinX, (block.MinY + block.MaxY) / 2); // on its left edge
        editor.Drawing.Press(edge, ToolModifiers.None, Near);
        editor.Drawing.Move(edge + new Point2(-20, 10), ToolModifiers.None);
        editor.Drawing.Release(edge + new Point2(-20, 10), ToolModifiers.None);

        Assert.Equal([id], editor.Drawing.Selection);
        Assert.Equal(PlotFrameStrings.SectionTitleBlock, editor.Element?.Title);
        var placed = session.State.TitleBlocks[0];
        Assert.Equal((PlacementCorner.BottomRight, 20.0, 10.0), (placed.Corner, placed.OffsetXMm, placed.OffsetYMm)); // measured from its corner
        Assert.Equal("20", editor.Element!.Fields.Single(f => f.Key == "offsetX").Value);

        editor.Drawing.Nudge(new Point2(30, 0)); // past the right border
        Assert.Equal(20, session.State.TitleBlocks[0].OffsetXMm);
        Assert.Equal(PlotFrameStrings.BlockOutsideArea, editor.Hint);

        editor.Drawing.Turn();
        Assert.Equal(PlotFrameStrings.TitleBlockNotTurned, editor.Hint);
    }

    [Fact]
    public void ATitleBlockAndAnElement_DeletedTogether_AreOneStep()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        editor.Drawing.Select([FrameDrawing.PlacementPrefix + StandardTitleBlock.Id, "rule"]);

        editor.Drawing.Delete();

        Assert.Empty(session.State.TitleBlocks);
        Assert.Equal(["name"], session.State.Elements.Select(e => e.Id));
        session.Undo();
        Assert.Equal(A3(), session.State);
    }

    [Fact]
    public void ATitleBlockOfTheLibrary_IsAddedAboveTheBlocksInItsCorner_AndUpdatedFromTheLibraryOnlyWhenAsked()
    {
        var library = Samples.Service();
        var history = RevisionHistoryBlock.Create(3) with { SourceLibrary = "user.local" };
        library.TitleBlockList.Add(history);
        var session = new FrameEditSession(A3(), Mine);
        var editor = new PlotFrameEditorViewModel(new TestHost(library), session, "en");
        var frameSection = editor.Sections.Single(s => s.Title == PlotFrameStrings.SectionTitleBlocks);
        var updateAll = frameSection.Fields.Single(f => f.Key == "updateAll");
        Assert.False(updateAll.IsEnabled); // nothing differs from the library

        session.Apply(FrameEdits.AddTitleBlock(history));

        var added = session.State.TitleBlocks[^1];
        Assert.Equal((history.Id, StandardTitleBlock.Create().HeightMm), (added.Block.Id, added.OffsetYMm)); // on top of the ISO block
        Assert.Null(added.Block.SourceLibrary); // the frame's copy says nothing of where it came from
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.StepAddTitleBlock, history.Id), session.UndoDescription);

        library.TitleBlockList[^1] = history with { Description = "changed in the library" };
        Assert.Equal(history.Description, session.State.TitleBlocks[^1].Block.Description); // the copy is what is drawn ...
        updateAll.Refresh();
        Assert.True(updateAll.IsEnabled);
        updateAll.Run(); // ... until the library's is asked for
        Assert.Equal("changed in the library", session.State.TitleBlocks[^1].Block.Description);
        Assert.Equal(PlotFrameStrings.StepUpdateTitleBlocks, session.UndoDescription);
    }

    [Fact]
    public void ASelectedTitleBlock_ChangesCorner_AndIsRemoved_FromItsFields()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        editor.Drawing.Select([FrameDrawing.PlacementPrefix + StandardTitleBlock.Id]);
        var fields = editor.Element!.Fields;

        fields.Single(f => f.Key == "corner").Value = PlotFrameStrings.CornerTopLeft;
        Assert.Equal(PlacementCorner.TopLeft, session.State.TitleBlocks[0].Corner);
        var box = session.State.BoundsOf(session.State.TitleBlocks[0]);
        Assert.Equal((session.State.Format.DrawingLeftMm, session.State.Format.DrawingTopMm), (box.MinX, box.MaxY));

        editor.Element!.Fields.Single(f => f.Key == "remove").Run();
        Assert.Empty(session.State.TitleBlocks);
        Assert.Null(editor.Element); // what was selected is gone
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
        Assert.Contains("{CreatedBy}", insert.Choices);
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
        Assert.False(DrawingCanvasBinding.Key(editor.Drawing, Key.E, KeyModifiers.None)); // a frame has no ellipses
        editor.Drawing.Escape();

        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.A, KeyModifiers.Control));
        DrawingCanvasBinding.Show(editor.Drawing, editor.Interaction);
        Assert.Equal(3, editor.Interaction.Outlines?.Count); // the title block, the line and the text
        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.Delete, KeyModifiers.None));
        Assert.Empty(session.State.Elements);
        Assert.Empty(session.State.TitleBlocks);
        session.Undo(); // one step brings both back
        Assert.Equal(A3(), session.State);
    }

    [Fact]
    public void TypedOnTheCanvas_ARectanglesSize_IsGivenWithEnter_AndShownInTheHint()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);
        DrawingCanvasBinding.Key(editor.Drawing, Key.B, KeyModifiers.None);
        editor.Drawing.Press(new Point2(40, 40), ToolModifiers.None, Near);

        Key[] keys = [Key.D2, Key.D5, Key.OemPeriod, Key.D5, Key.OemComma, Key.NumPad1, Key.D2];
        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.D2, KeyModifiers.Shift)); // @
        foreach (var key in keys)
        {
            Assert.True(DrawingCanvasBinding.Key(editor.Drawing, key, KeyModifiers.None));
        }

        Assert.Equal("@25.5,12", editor.Drawing.Typed);
        Assert.Contains("@25.5,12", editor.Hint, StringComparison.Ordinal);
        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.Enter, KeyModifiers.None));

        var rect = Assert.IsType<RectangleElement>(session.State.Elements[^1]);
        Assert.Equal((40.0, 40.0, 25.5, 12.0), (rect.X, rect.Y, rect.Width, rect.Height));
    }

    [Fact]
    public void ThePolyline_Circle_AndArcTools_MakeElementsOfTheirKind_WithTheirFields()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);

        Assert.True(DrawingCanvasBinding.Key(editor.Drawing, Key.C, KeyModifiers.None));
        Assert.True(editor.IsCircleTool);
        editor.Drawing.Press(new Point2(200, 150), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(210, 150), ToolModifiers.None, Near);
        var circle = Assert.IsType<CircleElement>(session.State.Elements[^1]);
        Assert.Equal((200.0, 150.0, 10.0), (circle.X, circle.Y, circle.Radius));

        editor.UseToolCommand.Execute(DrawTools.Polyline);
        editor.Drawing.Press(new Point2(250, 100), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(270, 100), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(270, 120), ToolModifiers.None, Near);
        editor.Drawing.Key(ToolKey.Close);
        var polyline = Assert.IsType<PolylineElement>(session.State.Elements[^1]);
        Assert.Equal((3, true), (polyline.Points.Count, polyline.Closed));

        editor.UseToolCommand.Execute(DrawTools.Arc);
        editor.Drawing.Press(new Point2(300, 100), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(320, 100), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(310, 110), ToolModifiers.None, Near);
        Assert.IsType<ArcElement>(session.State.Elements[^1]);

        editor.Drawing.Escape();
        editor.Drawing.Select([polyline.Id]);
        Assert.Equal(PlotFrameStrings.SectionPolyline, editor.Element?.Title);
        editor.Element!.Fields.Single(f => f.Key == "filled").Value = PlotFrameStrings.Yes;
        Assert.True(Assert.IsType<PolylineElement>(session.State.Elements.Single(e => e.Id == polyline.Id)).Filled);

        editor.Drawing.Select([circle.Id]);
        var radius = editor.Element!.Fields.Single(f => f.Key == "radius");
        radius.Value = "15";
        radius.Commit();
        Assert.Equal(15, Assert.IsType<CircleElement>(session.State.Elements.Single(e => e.Id == circle.Id)).Radius);

        editor.Drawing.Nudge(new Point2(5, 0)); // moved by the kit, mapped back onto the element
        Assert.Equal(205, Assert.IsType<CircleElement>(session.State.Elements.Single(e => e.Id == circle.Id)).X);
    }

    [Fact]
    public void AnElement_IsReshapedByItsGrips_AndATitleBlockHasNone()
    {
        var session = new FrameEditSession(A3(), Mine);
        var editor = Editor(session);

        editor.Drawing.Select([FrameDrawing.PlacementPrefix + StandardTitleBlock.Id, "rule"]);
        Assert.Equal([new Point2(30, 100), new Point2(130, 100)], editor.Drawing.Grips); // the line's ends only

        editor.Drawing.Press(new Point2(130, 100), ToolModifiers.None, Near);
        editor.Drawing.Move(new Point2(150, 110), ToolModifiers.None);
        editor.Drawing.Release(new Point2(150, 110), ToolModifiers.None);

        var rule = Assert.IsType<LineElement>(session.State.Elements.Single(e => e.Id == "rule"));
        Assert.Equal((30.0, 100.0, 150.0, 110.0, FramePen.Heavy), (rule.X1, rule.Y1, rule.X2, rule.Y2, rule.Pen));
        Assert.Equal(DrawingStrings.Format(DrawingStrings.StepReshape, "1"), session.UndoDescription);
    }
}
