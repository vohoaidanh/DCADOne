// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing.Tests;

/// <summary>CR-35 step 6d / ADR 0022: a point typed while drawing - a length along the pointer, a length at an angle, a step from the last
/// point or a place on the drawing - given to the tool as it is, with Enter; Backspace and Esc edit what is typed first.</summary>
public sealed class TypedEntryTests
{
    private const double Near = 0.5;

    private static readonly Point2 From = new(10, 10);

    [Theory]
    [InlineData("25", 35, 10)] // along the pointer (to the right)
    [InlineData("10<90", 10, 20)] // a length at an angle, counter-clockwise from +X
    [InlineData("@10<180", 0, 10)]
    [InlineData("@5,-2.5", 15, 7.5)] // a step from the last point
    [InlineData("3,4", 3, 4)] // a place on the drawing
    [InlineData("-3.5,0", -3.5, 0)]
    public void ATypedPoint_IsMeasuredFromTheLastPoint(string typed, double x, double y)
    {
        var point = TypedPoint.Parse(typed)?.Resolve(From, new Point2(40, 10));
        Assert.NotNull(point);
        Assert.Equal(x, point.Value.X, 9);
        Assert.Equal(y, point.Value.Y, 9);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1,2,3")]
    [InlineData("<5")]
    [InlineData("@")]
    [InlineData("5<")]
    public void WhatIsNoPoint_IsRefused(string typed) => Assert.Null(TypedPoint.Parse(typed));

    [Fact]
    public void WithoutALastPoint_OnlyAPlaceOnTheDrawingIsAPoint_AndALengthNeedsADirection()
    {
        Assert.Null(TypedPoint.Parse("25")!.Resolve(null, new Point2(5, 5)));
        Assert.Null(TypedPoint.Parse("@1,1")!.Resolve(null, new Point2(5, 5)));
        Assert.Equal(new Point2(1, 2), TypedPoint.Parse("1,2")!.Resolve(null, new Point2(5, 5)));
        Assert.Null(TypedPoint.Parse("25")!.Resolve(From, From)); // the pointer on the last point: no direction
    }

    [Fact]
    public void ALineIsDrawn_ByTypedLengths_OffTheGrid_AndItsPromptShowsWhatIsTyped()
    {
        var target = new DrawingList(new SnapGrid(5, 1));
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Line);
        Type(drawing, "1.5,2.5");
        drawing.Key(ToolKey.Enter); // the start
        drawing.Move(new Point2(30, 2.5), ToolModifiers.None);

        Type(drawing, "12.3");
        Assert.Equal("12.3", drawing.Typed);
        Assert.Contains("12.3", drawing.Prompt, StringComparison.Ordinal);
        drawing.Key(ToolKey.Enter);

        var line = Assert.IsType<LinePrimitive>(target.Shapes.Single());
        Assert.Equal(new Point2(1.5, 2.5), line.From);
        Assert.Equal(13.8, line.To.X, 9);
        Assert.Equal(2.5, line.To.Y, 9);
        Assert.Equal(string.Empty, drawing.Typed);
    }

    [Fact]
    public void BackspaceAndEsc_EditWhatIsTypedFirst_ThenTheShape()
    {
        var target = new DrawingList();
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Line);
        drawing.Press(Point2.Origin, ToolModifiers.None, Near);

        Type(drawing, "57");
        drawing.Key(ToolKey.Backspace);
        Assert.Equal("5", drawing.Typed);
        drawing.Escape();
        Assert.Equal(string.Empty, drawing.Typed);
        Assert.True(drawing.Tool!.IsBusy); // the line is still being drawn

        Assert.False(drawing.TypeChar('x')); // a letter is no part of a point
        Assert.Equal(string.Empty, drawing.Typed);
    }

    [Fact]
    public void WhatCannotBeAPoint_IsSaid_AndKeptToBeCorrected()
    {
        var drawing = new DrawingController(new DrawingList());
        drawing.SetTool(DrawTools.Line);
        Type(drawing, "25");
        drawing.Key(ToolKey.Enter); // no start yet: a length has nothing to be measured from

        Assert.Equal(DrawingStrings.NoteTypedPoint, drawing.Note);
        Assert.Equal("25", drawing.Typed);
        Assert.False(drawing.Tool!.IsBusy);
    }

    [Fact]
    public void WhileSelecting_NothingIsTyped()
    {
        var drawing = new DrawingController(new DrawingList());
        Assert.False(drawing.TypeChar('5'));
        Assert.Equal(string.Empty, drawing.Typed);
    }

    [Fact]
    public void ACircle_TakesATypedRadius_AndARectangle_ATypedSize()
    {
        var target = new DrawingList();
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Circle);
        drawing.Press(new Point2(5, 5), ToolModifiers.None, Near);
        drawing.Move(new Point2(5, 20), ToolModifiers.None);
        Type(drawing, "7.5");
        drawing.Key(ToolKey.Enter);
        var circle = Assert.IsType<CirclePrimitive>(target.Shapes[^1]);
        Assert.Equal(new Point2(5, 5), circle.Center);
        Assert.Equal(7.5, circle.Radius, 9);

        drawing.SetTool(DrawTools.Rectangle);
        drawing.Press(Point2.Origin, ToolModifiers.None, Near);
        Type(drawing, "@40,20");
        drawing.Key(ToolKey.Enter);
        Assert.Equal(new RectanglePrimitive(Point2.Origin, new Point2(40, 20)), target.Shapes[^1]);
    }

    [Fact]
    public void ThePolyline_GoesOnFromItsLastPoint()
    {
        var target = new DrawingList();
        var drawing = new DrawingController(target);
        drawing.SetTool(DrawTools.Polyline);
        drawing.Press(Point2.Origin, ToolModifiers.None, Near);
        Type(drawing, "@10,0");
        drawing.Key(ToolKey.Enter);
        Type(drawing, "10<90");
        drawing.Key(ToolKey.Enter);
        drawing.Key(ToolKey.Enter); // ends it

        var polyline = Assert.IsType<PolylinePrimitive>(target.Shapes.Single());
        Assert.Equal([Point2.Origin, new Point2(10, 0), new Point2(10, 10)], polyline.Points.Select(p => new Point2(Math.Round(p.X, 9), Math.Round(p.Y, 9))));
    }

    private static void Type(DrawingController drawing, string text)
    {
        foreach (var c in text)
        {
            drawing.TypeChar(c);
        }
    }
}
