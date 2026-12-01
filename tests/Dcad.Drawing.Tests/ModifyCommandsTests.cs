// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing.Tests;

/// <summary>CR-35 step 6e / ADR 0022: the modify commands of free drawing - copies with a step (the rows of a table), align, order (front,
/// back) and lock - each ONE named edit the host reviews and makes.</summary>
public sealed class ModifyCommandsTests
{
    /// <summary>A plain list that remembers every edit it was asked to make.</summary>
    private sealed class ListTarget(params Primitive[] shapes) : DrawingList(null, shapes)
    {
        public List<DrawingEdit> Edits { get; } = [];

        public override IReadOnlyList<string> Apply(DrawingEdit edit)
        {
            Edits.Add(edit);
            return base.Apply(edit);
        }
    }

    private static LinePrimitive Line(double x1, double y1, double x2, double y2) => new(new Point2(x1, y1), new Point2(x2, y2));

    private static RectanglePrimitive Box(double x1, double y1, double x2, double y2) => new(new Point2(x1, y1), new Point2(x2, y2));

    [Fact]
    public void CopiesWithAStep_AreOneEdit_EachAStepFurther_AndAreSelected()
    {
        var target = new ListTarget(Line(0, 0, 50, 0));
        var drawing = new DrawingController(target);
        drawing.SelectAll();

        drawing.CopyWithStep(new Point2(0, -5), 3);

        Assert.Equal([Line(0, 0, 50, 0), Line(0, -5, 50, -5), Line(0, -10, 50, -10), Line(0, -15, 50, -15)], target.Shapes);
        var copy = Assert.IsType<DuplicateItems>(Assert.Single(target.Edits));
        Assert.Equal(3, copy.Count);
        Assert.Equal(3, drawing.Selection.Count);
        Assert.DoesNotContain(target.Items[0].Id, drawing.Selection);
    }

    [Fact]
    public void NoCopies_OrNoStep_IsNothing()
    {
        var target = new ListTarget(Line(0, 0, 50, 0));
        var drawing = new DrawingController(target);
        drawing.SelectAll();

        drawing.CopyWithStep(new Point2(0, -5), 0);
        drawing.CopyWithStep(Point2.Origin, 2);

        Assert.Empty(target.Edits);
    }

    [Theory]
    [InlineData(DrawingAlign.Left, 0, 10, 0, 0)]
    [InlineData(DrawingAlign.Right, 20, 10, 20, 0)]
    [InlineData(DrawingAlign.CentreX, 10, 10, 10, 0)]
    [InlineData(DrawingAlign.Bottom, 0, 0, 20, 0)]
    [InlineData(DrawingAlign.Top, 0, 10, 20, 15)]
    [InlineData(DrawingAlign.CentreY, 0, 5, 20, 7.5)]
    public void Align_MovesEachItemsBox_ToTheSelectionsEdge_InOneStep(DrawingAlign how, double ax, double ay, double bx, double by)
    {
        var target = new ListTarget(Box(0, 10, 10, 20), Box(20, 0, 30, 5));
        var drawing = new DrawingController(target);
        drawing.SelectAll();

        drawing.Align(how);

        Assert.Equal(new Point2(ax, ay), ((RectanglePrimitive)target.Shapes[0]).Corner1);
        Assert.Equal(new Point2(bx, by), ((RectanglePrimitive)target.Shapes[1]).Corner1);
        Assert.IsType<MoveEach>(Assert.Single(target.Edits));
    }

    [Fact]
    public void Align_NeedsTwoItems()
    {
        var target = new ListTarget(Box(0, 10, 10, 20));
        var drawing = new DrawingController(target);
        drawing.SelectAll();

        drawing.Align(DrawingAlign.Left);

        Assert.Empty(target.Edits);
    }

    [Fact]
    public void ToFrontAndToBack_ChangeTheOrder_AndKeepTheSelection()
    {
        var target = new ListTarget(Line(0, 0, 1, 0), Line(0, 1, 1, 1), Line(0, 2, 1, 2));
        var first = target.Items[0].Id;
        var drawing = new DrawingController(target);
        drawing.Select([first]);

        drawing.BringToFront();
        Assert.Equal(first, target.Items[^1].Id);
        Assert.Equal([first], drawing.Selection);

        drawing.SendToBack();
        Assert.Equal(first, target.Items[0].Id);
        Assert.All(target.Edits, e => Assert.IsType<ReorderItems>(e));
    }

    [Fact]
    public void ALockedItem_IsPickedButNotChanged_UntilUnlocked()
    {
        var target = new ListTarget(Line(0, 0, 10, 0));
        var id = target.Items[0].Id;
        var drawing = new DrawingController(target);
        drawing.Select([id]);

        drawing.Lock(true);
        Assert.Equal(DrawingItemAccess.Locked, target.Items[0].Access);
        drawing.Delete();
        Assert.Equal(DrawingStrings.NoteLocked, drawing.Note);
        Assert.Single(target.Items);

        drawing.Select([id]); // a locked item is still picked
        drawing.Lock(false);
        Assert.Equal(DrawingItemAccess.Editable, target.Items[0].Access);
        drawing.Delete();
        Assert.Empty(target.Items);
    }
}
