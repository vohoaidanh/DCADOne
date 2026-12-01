// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Drawing.Tests;

/// <summary>CR-35 step 6 / ADR 0022: object snaps - the ends, middles and centres of the shapes there are, and where two straight edges
/// cross - win over the grid near the pointer, for a tool, a drag and a grip; the host's own points (a border) join them.</summary>
public sealed class ObjectSnapTests
{
    private const double Near = 0.5;

    private static readonly SnapGrid Coarse = new(5, 1);

    private static LinePrimitive Line(double x1, double y1, double x2, double y2) => new(new Point2(x1, y1), new Point2(x2, y2));

    [Fact]
    public void EveryShape_SaysItsEnds_Middles_AndCentre()
    {
        Assert.Equal(
            [new(new Point2(0, 0), ObjectSnapKind.End), new(new Point2(10, 0), ObjectSnapKind.End), new(new Point2(5, 0), ObjectSnapKind.Middle)],
            ObjectSnaps.Of(Line(0, 0, 10, 0)));

        var rect = ObjectSnaps.Of(new RectanglePrimitive(new Point2(0, 0), new Point2(10, 4)));
        Assert.Equal(4, rect.Count(p => p.Kind == ObjectSnapKind.End));
        Assert.Contains(new ObjectSnapPoint(new Point2(10, 2), ObjectSnapKind.Middle), rect);
        Assert.Contains(new ObjectSnapPoint(new Point2(5, 2), ObjectSnapKind.Centre), rect);

        var closed = ObjectSnaps.Of(new PolylinePrimitive(ValueList.From([new Point2(0, 0), new Point2(4, 0), new Point2(4, 4)]), true));
        Assert.Contains(new ObjectSnapPoint(new Point2(2, 2), ObjectSnapKind.Middle), closed); // the closing edge too

        Assert.Equal([new(new Point2(3, 3), ObjectSnapKind.Centre)], ObjectSnaps.Of(new CirclePrimitive(new Point2(3, 3), 2)));

        var arc = ObjectSnaps.Of(new ArcPrimitive(new Point2(0, 0), 5, 0, 90));
        Assert.Contains(arc, p => p.Kind == ObjectSnapKind.End && DrawTools.Distance(p.At, new Point2(0, 5)) < 1e-9);
        Assert.Contains(new ObjectSnapPoint(new Point2(0, 0), ObjectSnapKind.Centre), arc);

        Assert.Equal([new(new Point2(1, 2), ObjectSnapKind.End)], ObjectSnaps.Of(new TextPrimitive(new Point2(1, 2), "A", 2.5)));
    }

    [Fact]
    public void TheNearestPoint_WithinTheTolerance_Wins_AndTwoCrossingEdges_GiveTheirIntersection()
    {
        Primitive[] shapes = [Line(0, 0, 10, 10), Line(0, 10, 10, 0)];

        Assert.Equal(new ObjectSnapPoint(new Point2(10, 10), ObjectSnapKind.End), ObjectSnaps.Nearest(shapes, [], new Point2(9.7, 9.8), Near));
        Assert.Equal(new ObjectSnapPoint(new Point2(5, 5), ObjectSnapKind.Intersection), ObjectSnaps.Nearest(shapes, [], new Point2(5.2, 4.9), Near));
        Assert.Null(ObjectSnaps.Nearest(shapes, [], new Point2(2, 7), Near));

        // A middle and an intersection at the same point: the stronger one names it.
        Primitive[] cross = [Line(0, 5, 10, 5), Line(5, 0, 5, 10)];
        Assert.Equal(ObjectSnapKind.Intersection, ObjectSnaps.Nearest(cross, [], new Point2(5.1, 5.1), Near)?.Kind);
    }

    [Fact]
    public void ALineTool_StartsExactly_OnAnEnd_OffTheGrid_AndTheMarkSaysWhich()
    {
        var target = new DrawingList(Coarse, Line(1.3, 0.7, 20, 0.7));
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Line);

        drawing.Move(new Point2(1.5, 0.5), ToolModifiers.None, Near);
        Assert.Equal(new ObjectSnapPoint(new Point2(1.3, 0.7), ObjectSnapKind.End), drawing.SnapMark);

        drawing.Press(new Point2(1.5, 0.5), ToolModifiers.None, Near);
        drawing.Press(new Point2(10.2, 9.8), ToolModifiers.None, Near); // nothing near: the grid
        Assert.Equal(Line(1.3, 0.7, 10, 10), target.Shapes[^1]);
        Assert.Null(drawing.SnapMark);
    }

    [Fact]
    public void WithObjectSnapsOff_OnlyTheGridIsUsed()
    {
        var target = new DrawingList(Coarse, Line(1.3, 0.7, 20, 0.7));
        var drawing = new DrawingController(target) { UseObjectSnaps = false };
        drawing.SetTool(DrawTools.Line);

        drawing.Press(new Point2(1.5, 0.5), ToolModifiers.None, Near);
        drawing.Press(new Point2(10, 10), ToolModifiers.None, Near);

        Assert.Equal(Line(0, 0, 10, 10), target.Shapes[^1]);
        Assert.Null(drawing.SnapMark);
    }

    [Fact]
    public void ADrag_FromAMiddle_LandsExactlyOnAnotherShapesEnd_ItsOwnPointsAreNoTarget()
    {
        var target = new DrawingList(Coarse, Line(0, 0, 10, 0), Line(13.3, 6.6, 13.3, 20));
        var drawing = new DrawingController(target);
        drawing.Press(new Point2(2, 0), ToolModifiers.None, Near);
        drawing.Release(new Point2(2, 0), ToolModifiers.None);

        drawing.Press(new Point2(5.1, 0.1), ToolModifiers.None, Near); // the selected line's middle is the base point
        drawing.Move(new Point2(13.2, 6.7), ToolModifiers.None, Near);
        Assert.Equal(8.3, drawing.DragOffset.X, 9);
        Assert.Equal(6.6, drawing.DragOffset.Y, 9);
        drawing.Release(new Point2(13.2, 6.7), ToolModifiers.None);

        var moved = Assert.IsType<LinePrimitive>(target.Shapes[0]);
        Assert.Equal(8.3, moved.From.X, 9);
        Assert.Equal(6.6, moved.From.Y, 9);
    }

    [Fact]
    public void AGrip_IsDraggedOntoAnotherShapesMiddle()
    {
        var target = new DrawingList(Coarse, Line(0, 0, 10, 0), Line(20, 3, 20, 10.4));
        var drawing = new DrawingController(target);
        drawing.Select([target.Items[0].Id]);

        drawing.Press(new Point2(10, 0), ToolModifiers.None, Near);
        drawing.Move(new Point2(20.1, 6.6), ToolModifiers.None, Near);
        drawing.Release(new Point2(20.1, 6.6), ToolModifiers.None);

        var reshaped = Assert.IsType<LinePrimitive>(target.Shapes[0]);
        Assert.Equal(20, reshaped.To.X, 9);
        Assert.Equal(6.7, reshaped.To.Y, 9);
    }

    /// <summary>A host with points of its own (the edge of its paper).</summary>
    private sealed class Bordered() : DrawingList(Coarse), IDrawingTarget
    {
        IEnumerable<ObjectSnapPoint> IDrawingTarget.SnapPoints(Rect2 region) => [new(new Point2(2.2, 3.3), ObjectSnapKind.Border)];
    }

    [Fact]
    public void TheHostsOwnPoints_AreSnappedTo()
    {
        var target = new Bordered();
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Line);

        drawing.Press(new Point2(2, 3.5), ToolModifiers.None, Near);
        drawing.Press(new Point2(10, 10), ToolModifiers.None, Near);

        Assert.Equal(Line(2.2, 3.3, 10, 10), target.Shapes[^1]);
    }
}
