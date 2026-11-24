// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing.Tests;

/// <summary>ADR 0022 D2: the drawing controller against a host that keeps a plain list - one named edit per gesture, selection, window,
/// drag, the keys, and the host's grid.</summary>
public sealed class DrawingControllerTests
{
    private const double Near = 0.5;

    /// <summary>A host that keeps its shapes in a list and remembers every edit it was asked for.</summary>
    private sealed class ListTarget(SnapGrid? grid = null, params Primitive[] shapes) : IDrawingTarget
    {
        public List<DrawingEdit> Edits { get; } = [];

        public IReadOnlyList<Primitive> Shapes { get; private set; } = shapes;

        public SnapGrid Grid { get; } = grid ?? SnapGrid.Default;

        public void Apply(DrawingEdit edit)
        {
            Edits.Add(edit);
            Shapes = DrawingEdits.Apply(Shapes, edit);
        }
    }

    private static LinePrimitive Line(double x1, double y1, double x2, double y2) => new(new Point2(x1, y1), new Point2(x2, y2));

    [Fact]
    public void ALineDrawn_IsOneNamedEdit_AndTheToolStaysArmed()
    {
        var target = new ListTarget();
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Line);

        drawing.Press(Point2.Origin, ToolModifiers.None, Near);
        drawing.Move(new Point2(5, 0), ToolModifiers.None);
        Assert.NotEmpty(drawing.Preview);
        drawing.Press(new Point2(10, 0), ToolModifiers.None, Near);

        var edit = Assert.IsType<AddShapes>(Assert.Single(target.Edits));
        Assert.Equal(DrawingStrings.Format(DrawingStrings.StepAdd, DrawingStrings.ShapeLine), edit.Description);
        Assert.Equal(Line(0, 0, 10, 0), Assert.Single(target.Shapes));
        Assert.NotNull(drawing.Tool);
    }

    [Fact]
    public void ATool_SnapsOnTheHostsGrid()
    {
        var target = new ListTarget(new SnapGrid(5, 1));
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Rectangle);

        drawing.Press(new Point2(1, 1), ToolModifiers.None, Near);
        drawing.Press(new Point2(23, 12), ToolModifiers.None, Near);

        Assert.Equal(new RectanglePrimitive(Point2.Origin, new Point2(25, 10)), Assert.Single(target.Shapes));
    }

    [Fact]
    public void APress_SelectsTheShapeOnTop_ShiftAddsAndTakesAway_AndNothingClears()
    {
        var target = new ListTarget(null, Line(0, 0, 10, 0), Line(0, 0, 10, 0), Line(0, 20, 10, 20));
        var drawing = new DrawingController(target);

        drawing.Press(new Point2(5, 0.2), ToolModifiers.None, Near);
        drawing.Release(new Point2(5, 0.2), ToolModifiers.None);
        Assert.Equal([1], drawing.Selection); // the later one is on top

        drawing.Press(new Point2(5, 20), ToolModifiers.Shift, Near);
        drawing.Release(new Point2(5, 20), ToolModifiers.Shift);
        Assert.Equal([1, 2], drawing.Selection.Order());
        drawing.Press(new Point2(5, 20), ToolModifiers.Shift, Near);
        drawing.Release(new Point2(5, 20), ToolModifiers.Shift);
        Assert.Equal([1], drawing.Selection);

        drawing.Press(new Point2(50, 50), ToolModifiers.None, Near);
        drawing.Release(new Point2(50, 50), ToolModifiers.None);
        Assert.Empty(drawing.Selection);
    }

    [Fact]
    public void AWindow_LeftToRightTakesWhatIsInside_RightToLeftWhatItTouches()
    {
        var target = new ListTarget(null, Line(0, 0, 10, 0), Line(5, 5, 40, 5));
        var inside = new DrawingController(target);
        var touching = new DrawingController(target);

        inside.Press(new Point2(-1, -1), ToolModifiers.None, Near);
        inside.Move(new Point2(20, 10), ToolModifiers.None);
        Assert.True(inside.WindowIsInside);
        inside.Release(new Point2(20, 10), ToolModifiers.None);
        touching.Press(new Point2(20, 10), ToolModifiers.None, Near);
        touching.Move(new Point2(-1, -1), ToolModifiers.None);
        touching.Release(new Point2(-1, -1), ToolModifiers.None);

        Assert.Equal([0], inside.Selection);
        Assert.Equal([0, 1], touching.Selection.Order());
        Assert.Null(inside.Window);
        Assert.Empty(target.Edits); // selecting changes nothing
    }

    [Fact]
    public void ADrag_MovesTheSelectionOnTheGrid_AsOneEdit_AndAClickMovesNothing()
    {
        var target = new ListTarget(null, Line(0, 0, 10, 0));
        var drawing = new DrawingController(target);

        drawing.Press(new Point2(5, 0), ToolModifiers.None, Near);
        drawing.Release(new Point2(5, 0), ToolModifiers.None);
        Assert.Empty(target.Edits);

        drawing.Press(new Point2(5, 0), ToolModifiers.None, Near);
        drawing.Move(new Point2(7, 1), ToolModifiers.None);
        drawing.Move(new Point2(8.1, 2.4), ToolModifiers.None);
        Assert.NotEmpty(drawing.Preview);
        drawing.Release(new Point2(8.1, 2.4), ToolModifiers.None);

        var move = Assert.IsType<MoveShapes>(Assert.Single(target.Edits));
        Assert.Equal(new Point2(2.5, 2.5), move.By);
        Assert.Equal(Line(2.5, 2.5, 12.5, 2.5), Assert.Single(target.Shapes));
    }

    [Fact]
    public void Esc_EndsTheShapeBeingDrawn_ThenTheTool_ThenTheSelection()
    {
        var target = new ListTarget(null, Line(0, 0, 10, 0));
        var drawing = new DrawingController(target);
        drawing.Select([0]);
        drawing.SetTool(DrawTools.Line);
        drawing.Press(Point2.Origin, ToolModifiers.None, Near);

        drawing.Escape();
        Assert.False(drawing.Tool!.IsBusy);
        drawing.Escape();
        Assert.Null(drawing.Tool);
        Assert.Equal([0], drawing.Selection);
        drawing.Escape();
        Assert.Empty(drawing.Selection);
        Assert.Empty(target.Edits);
    }

    [Fact]
    public void TheSelection_IsNudged_Turned_Mirrored_Duplicated_AndDeleted_EachAsOneEdit()
    {
        var target = new ListTarget(null, Line(0, 0, 10, 0));
        var drawing = new DrawingController(target);
        drawing.SelectAll();

        drawing.Nudge(new Point2(0, 1.25));
        drawing.Turn();
        drawing.Mirror();
        drawing.Duplicate(new Point2(20, 0));
        Assert.Equal([1], drawing.Selection); // the copy
        drawing.Delete();

        Assert.Equal([typeof(MoveShapes), typeof(ReplaceShapes), typeof(ReplaceShapes), typeof(AddShapes), typeof(DeleteShapes)], target.Edits.Select(e => e.GetType()));
        Assert.Single(target.Shapes);
        Assert.Empty(drawing.Selection);
    }

    [Fact]
    public void AText_IsAskedOfTheHost_WhereItWasClicked()
    {
        var target = new ListTarget();
        var drawing = new DrawingController(target);
        Point2? asked = null;
        drawing.TextRequested += (_, at) => asked = at;
        drawing.SetTool(DrawTools.Text);

        drawing.Press(new Point2(10, 10), ToolModifiers.None, Near);

        Assert.Equal(new Point2(10, 10), asked);
        Assert.Empty(target.Edits); // the host adds the text it is given
    }

    [Fact]
    public void AShape_IsPickedOnWhatIsDrawn_NotInsideAnEmptyOutline()
    {
        var box = new RectanglePrimitive(Point2.Origin, new Point2(20, 10));

        Assert.True(PrimitiveGeometry.Distance(box, new Point2(10, 0.2)) < Near);
        Assert.True(PrimitiveGeometry.Distance(box, new Point2(10, 5)) > Near);
        Assert.Equal(0, PrimitiveGeometry.Distance(new TextPrimitive(Point2.Origin, "ABC", 3), new Point2(1, 1)));
        Assert.True(PrimitiveGeometry.Distance(new CirclePrimitive(Point2.Origin, 5), new Point2(0, 5.1)) < Near);
    }
}
