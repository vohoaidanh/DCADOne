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
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

public sealed class ShapeDrawingToolTests
{
    private static ToolContext NewContext()
    {
        var doc = Empty().Run(new AddSheet(NewSheet(1, 1)));
        var sheet = doc.Sheets[S(1)];
        return new ToolContext
        {
            Document = doc,
            SheetId = sheet.Id,
            Scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog),
            State = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600)),
        };
    }

    [Fact]
    public void DrawLineTool_PreviewsLine_AndEmitsAddSheetGraphicOnSecondClick()
    {
        var context = NewContext();
        var id = SheetGraphicId.New();
        var tool = new DrawLineTool(() => id);

        Assert.False(tool.IsDrawing);
        tool.PointerDown(context, new Point2(10, 10));
        Assert.True(tool.IsDrawing);
        Assert.Equal(2, context.State.ToolPreview?.Count);

        tool.PointerMove(context, new Point2(50, 60));
        Assert.Equal(new Point2(10, 10), context.State.ToolPreview?[0]);
        Assert.Equal(new Point2(50, 60), context.State.ToolPreview?[1]);

        tool.PointerDown(context, new Point2(50, 60));
        Assert.False(tool.IsDrawing);
        Assert.Null(context.State.ToolPreview);

        var cmd = Assert.Single(context.Commands.OfType<AddSheetGraphic>());
        Assert.Equal(id, cmd.Graphic.Id);
        var line = Assert.IsType<LinePrimitive>(cmd.Graphic.Primitive);
        Assert.Equal(new Point2(10, 10), line.From);
        Assert.Equal(new Point2(50, 60), line.To);
    }

    [Fact]
    public void DrawRectangleTool_PreviewsRectangle_AndEmitsAddSheetGraphic()
    {
        var context = NewContext();
        var id = SheetGraphicId.New();
        var tool = new DrawRectangleTool(() => id);

        tool.PointerDown(context, new Point2(20, 20));
        Assert.True(tool.IsDrawing);

        tool.PointerMove(context, new Point2(80, 50));
        Assert.Equal(5, context.State.ToolPreview?.Count);

        tool.PointerDown(context, new Point2(80, 50));
        Assert.False(tool.IsDrawing);

        var cmd = Assert.Single(context.Commands.OfType<AddSheetGraphic>());
        var rect = Assert.IsType<RectanglePrimitive>(cmd.Graphic.Primitive);
        Assert.Equal(new Point2(20, 20), rect.Corner1);
        Assert.Equal(new Point2(80, 50), rect.Corner2);
    }

    [Fact]
    public void DrawEllipseTool_PreviewsEllipse_AndEmitsAddSheetGraphic()
    {
        var context = NewContext();
        var id = SheetGraphicId.New();
        var tool = new DrawEllipseTool(() => id);

        tool.PointerDown(context, new Point2(100, 100));
        Assert.True(tool.IsDrawing);

        tool.PointerMove(context, new Point2(120, 110));
        Assert.NotNull(context.State.ToolPreview);
        Assert.True(context.State.ToolPreview.Count > 10);

        tool.PointerDown(context, new Point2(120, 110));
        Assert.False(tool.IsDrawing);

        var cmd = Assert.Single(context.Commands.OfType<AddSheetGraphic>());
        var ellipse = Assert.IsType<EllipsePrimitive>(cmd.Graphic.Primitive);
        Assert.Equal(new Point2(100, 100), ellipse.Center);
        Assert.Equal(20.0, ellipse.RadiusX, precision: 3);
        Assert.Equal(10.0, ellipse.RadiusY, precision: 3);
    }

    [Fact]
    public void DrawPolylineTool_CollectsPoints_AndFinishEmitsAddSheetGraphic()
    {
        var context = NewContext();
        var id = SheetGraphicId.New();
        var tool = new DrawPolylineTool(() => id);

        tool.PointerDown(context, new Point2(10, 10));
        tool.PointerDown(context, new Point2(30, 20));
        tool.PointerDown(context, new Point2(40, 50));

        Assert.Equal(3, tool.Points.Count);

        tool.PointerMove(context, new Point2(50, 60));
        Assert.Equal(4, context.State.ToolPreview?.Count);

        var finished = tool.Finish(context);
        Assert.True(finished);
        Assert.False(tool.IsDrawing);
        Assert.Null(context.State.ToolPreview);

        var cmd = Assert.Single(context.Commands.OfType<AddSheetGraphic>());
        var polyline = Assert.IsType<PolylinePrimitive>(cmd.Graphic.Primitive);
        Assert.Equal(3, polyline.Points.Count);
        Assert.False(polyline.Closed);
    }
}

