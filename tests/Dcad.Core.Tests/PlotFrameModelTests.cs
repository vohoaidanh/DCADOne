// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>CR-35: a plot frame is a page format, title blocks put against a corner, and drawn elements - the model and its rules.</summary>
public sealed class PlotFrameModelTests
{
    private static PlotFrame A3(params TitleBlockPlacement[] placements) =>
        PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with { TitleBlocks = [.. placements] };

    private static TitleBlockPlacement Box(PlacementCorner corner, double x = 0, double y = 0) => new()
    {
        Block = new TitleBlock { Id = "box", WidthMm = 60, HeightMm = 20 },
        Corner = corner,
        OffsetXMm = x,
        OffsetYMm = y,
    };

    [Theory]
    [InlineData(PlacementCorner.BottomRight, 350, 10)]
    [InlineData(PlacementCorner.BottomLeft, 25, 10)]
    [InlineData(PlacementCorner.TopRight, 350, 267)]
    [InlineData(PlacementCorner.TopLeft, 25, 267)]
    public void ATitleBlock_SitsAgainstItsCornerOfTheDrawingArea(PlacementCorner corner, double minX, double minY)
    {
        var frame = A3();
        var bounds = frame.BoundsOf(Box(corner));

        Assert.Equal((minX, minY, minX + 60, minY + 20), (bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));
    }

    [Fact]
    public void AnOffset_MovesTheBlockInsideTheDrawingArea_FromItsCorner()
    {
        var frame = A3();

        var fromBottomRight = frame.BoundsOf(Box(PlacementCorner.BottomRight, x: 10, y: 40));
        var fromTopLeft = frame.BoundsOf(Box(PlacementCorner.TopLeft, x: 10, y: 40));

        Assert.Equal((340.0, 50.0), (fromBottomRight.MinX, fromBottomRight.MinY));
        Assert.Equal((35.0, 227.0), (fromTopLeft.MinX, fromTopLeft.MinY));
    }

    [Fact]
    public void AShippedFrame_HasTheStandardTitleBlock_AtItsCorner_AndAPlainOneHasNone()
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId];
        var placement = Assert.Single(frame.TitleBlocks);

        Assert.Equal(RevisionTitleBlock.Id, placement.Block.Id);
        Assert.Equal((310.0, 40.0), (placement.Block.WidthMm, placement.Block.HeightMm));
        Assert.Equal(PlacementCorner.BottomRight, placement.Corner);
        Assert.Empty(PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapePlainId].TitleBlocks);
    }

    [Fact]
    public void ThePageFormat_SaysTheDrawingArea_FromMarginsAndTheLabelStrip()
    {
        var format = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId].Format;

        Assert.Equal((25.0, 10.0, 410.0, 287.0), (format.DrawingLeftMm, format.DrawingBottomMm, format.DrawingRightMm, format.DrawingTopMm));
        Assert.Equal((8, 6), (format.Grid.Columns, format.Grid.Rows));
    }

    [Fact]
    public void TheStandardBlock_ScalesToTheSize_AndKeepsEveryElementInsideIt()
    {
        var small = StandardTitleBlock.Create(175, 35);

        Assert.Equal(1 + 11 + 24 + 3, small.Elements.Count); // the frame, eleven lines, a caption and a value per cell, three dates
        Assert.Empty(FrameValidator.Validate(PlotFrameDefaults.Shipped[PlotFrameDefaults.A4PortraitId]));
        var company = small.Elements.OfType<TextElement>().Single(t => t.Id == "caption-LegalOwner");
        Assert.True(company.X > 130 && company.Y > 30, "the company is top right");
    }

    [Fact]
    public void ATitleBlockAt_IsTheOneOnTop()
    {
        var lower = Box(PlacementCorner.BottomLeft) with { Block = new TitleBlock { Id = "lower", WidthMm = 60, HeightMm = 20 } };
        var upper = Box(PlacementCorner.BottomLeft) with { Block = new TitleBlock { Id = "upper", WidthMm = 60, HeightMm = 20 } };
        var frame = A3(lower, upper);

        Assert.Equal("upper", frame.PlacementAt(new Point2(30, 15))?.Block.Id);
        Assert.Null(frame.PlacementAt(new Point2(200, 150)));
    }

    [Fact]
    public void ARevisionHistory_IsAHeaderAndRows_ThatNameTheNewestRevisionsFirst()
    {
        var block = RevisionHistoryBlock.Create(4);

        Assert.Equal((180.0, 5.0 + (4 * 5.0)), (block.WidthMm, block.HeightMm));
        Assert.True(RevisionHistoryBlock.IsRevisionHistory(block.Id));
        var texts = block.Elements.OfType<TextElement>().ToList();
        Assert.Equal("{Revision[1].Rev}", texts.Single(t => t.Id == "row1-Revision").Text);
        Assert.Equal("{Revision[4].Description}", texts.Single(t => t.Id == "row4-Description").Text);
        Assert.True(texts.Single(t => t.Id == "row1-Revision").Y > texts.Single(t => t.Id == "row4-Revision").Y); // the newest on top
        Assert.Empty(FrameValidator.Validate(A3(new TitleBlockPlacement { Block = block, OffsetYMm = 40 })));
    }

    [Theory]
    [InlineData(PlotFrameDefaults.A3LandscapeId, RevisionTitleBlock.Id, 7)]
    [InlineData(PlotFrameDefaults.A1LandscapeId, RevisionTitleBlock.Id, 7)]
    [InlineData(PlotFrameDefaults.DcadA3CoverId, RevisionTitleBlock.Id, 7)]
    [InlineData(PlotFrameDefaults.A4LandscapeId, RevisionTitleBlock.A4Id, 6)]
    [InlineData(PlotFrameDefaults.A4PortraitId, RevisionTitleBlock.A4PortraitId, 4)]
    public void AShippedFrame_HasTheHistoryInItsTitleBlock_AsWideAsThePaperAllows(string frameId, string blockId, int rows)
    {
        var frame = PlotFrameDefaults.Shipped[frameId];

        var block = Assert.Single(frame.TitleBlocks).Block;

        Assert.Equal(blockId, block.Id);
        Assert.Empty(FrameValidator.Validate(frame));
        var texts = block.Elements.OfType<TextElement>().ToList();
        Assert.Equal(rows, texts.Count(t => t.Text.Contains("].Description}", StringComparison.Ordinal)));
        Assert.Contains(texts, t => t.Text == "{DocumentNumber}"); // and the whole title block
        Assert.Equal(block.Elements.Count, block.Elements.Select(e => e.Id).Distinct().Count());
    }

    [Fact]
    public void TheHistory_IsAtTheLeftOfTheTitleBlock_JoinedToIt_AndAsHigh()
    {
        var block = RevisionTitleBlock.For(PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId].Format);

        var boxes = block.Elements.OfType<RectangleElement>().ToList();
        Assert.Equal([(0.0, 130.0, 40.0), (130.0, 180.0, 40.0)], boxes.Select(b => (b.X, b.Width, b.Height)));
        Assert.All(block.Elements.OfType<TextElement>().Where(t => t.Text.StartsWith("{Revision[", StringComparison.Ordinal)), t => Assert.True(t.X < 130));
    }

    [Fact]
    public void APaperTooNarrowForAnyOfThem_GetsThePlainTitleBlock()
    {
        var format = PlotFrameDefaults.Shipped[PlotFrameDefaults.A4PortraitId].Format;

        Assert.Equal(StandardTitleBlock.Id, RevisionTitleBlock.For(format with { WidthMm = 148 }).Id);
    }

    [Fact]
    public void TheHistoryOfAPage_IsFoundUnderThePointer_InAnyBlockThatPrintsOne()
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId]; // the block: x 100..410, y 10..50
        var old = A3(new TitleBlockPlacement { Block = StandardTitleBlock.Create() }, new TitleBlockPlacement { Block = RevisionHistoryBlock.Create(4), OffsetYMm = 40 });

        Assert.True(frame.HasRevisionHistoryAt(new Point2(150, 30)));
        Assert.True(frame.HasRevisionHistoryAt(new Point2(101, 12)));
        Assert.True(frame.HasRevisionHistoryAt(new Point2(228, 48))); // its header too
        Assert.False(frame.HasRevisionHistoryAt(new Point2(300, 30)));
        Assert.False(frame.HasRevisionHistoryAt(new Point2(150, 120)));
        Assert.True(old.HasRevisionHistoryAt(new Point2(300, 60)));
        Assert.False(old.HasRevisionHistoryAt(new Point2(300, 30)));
    }

    [Fact]
    public void TheValidator_RefusesABlockOffThePaper_ElementsOutsideTheirBlock_AndTooManyElements()
    {
        var offPaper = A3(Box(PlacementCorner.BottomRight, y: 5000));
        var negative = A3(Box(PlacementCorner.BottomRight, x: -10));
        var outside = A3(new TitleBlockPlacement { Block = new TitleBlock { Id = "b", WidthMm = 50, HeightMm = 10, Elements = [new LineElement { Id = "l", X1 = 0, Y1 = 0, X2 = 80, Y2 = 0 }] } });
        var many = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with
        {
            Elements = [.. Enumerable.Range(0, FrameValidator.MaxElements + 1).Select(i => (FrameElement)new LineElement { Id = $"l{i}", X1 = 0, Y1 = 0, X2 = 1, Y2 = 1 })],
        };
        var twice = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with
        {
            Elements = [new LineElement { Id = "same", X1 = 0, Y1 = 0, X2 = 1, Y2 = 1 }, new LineElement { Id = "same", X1 = 0, Y1 = 0, X2 = 2, Y2 = 2 }],
        };
        var fine = A3(Box(PlacementCorner.BottomRight, y: 40));

        Assert.Contains(FrameValidator.Validate(offPaper), e => e.Code == "FRAME_BLOCK_TOO_BIG");
        Assert.Contains(FrameValidator.Validate(negative), e => e.Code == "FRAME_BLOCK_TOO_BIG");
        Assert.Contains(FrameValidator.Validate(outside), e => e.Code == "FRAME_ELEMENT_OUTSIDE");
        Assert.Contains(FrameValidator.Validate(many), e => e.Code == "FRAME_ELEMENT_LIMIT");
        Assert.Contains(FrameValidator.Validate(twice), e => e.Code == "FRAME_ELEMENT_ID_INVALID");
        Assert.Empty(FrameValidator.Validate(fine));
    }

    [Fact]
    public void ThePageFormat_IsChecked_AloneOfTheTitleBlocks()
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId];

        Assert.Contains(FrameValidator.Validate(frame with { Format = frame.Format with { Grid = new ReferenceGrid { Columns = 0, Rows = 3 } } }), e => e.Code == "FRAME_GRID_INVALID");
        Assert.Contains(FrameValidator.Validate(frame with { Format = frame.Format with { WidthMm = 0 } }), e => e.Code == "FRAME_SIZE_INVALID");
        Assert.Contains(FrameValidator.Validate(frame with { Format = frame.Format with { MarginLeftMm = 500 } }), e => e.Code == "FRAME_FORMAT_INVALID");
    }

    [Fact]
    public void SetPlotFrame_RefusesAFrameThatCannotBeDrawn_AndKeepsTheProject()
    {
        var store = new DocumentStore(ProjectDocument.Create("T", DateTimeOffset.UnixEpoch), new CommandContext(TestParts.Catalog));
        var before = store.Current;

        var refused = store.Execute(new SetPlotFrame(A3(Box(PlacementCorner.BottomRight, y: 5000))));

        Assert.False(refused.Succeeded);
        Assert.Same(before, store.Current);
        Assert.True(store.Execute(new SetPlotFrame(A3(Box(PlacementCorner.BottomRight, y: 40)))).Succeeded);
    }

    [Fact]
    public void TheStandardTitleBlock_IsMadeOncePerSize()
    {
        Assert.Same(StandardTitleBlock.Create(180, 40), StandardTitleBlock.Create(180, 40));
        Assert.NotSame(StandardTitleBlock.Create(180, 40), StandardTitleBlock.Create(175, 35));
    }

    [Theory]
    [InlineData(PlacementCorner.BottomRight)]
    [InlineData(PlacementCorner.BottomLeft)]
    [InlineData(PlacementCorner.TopRight)]
    [InlineData(PlacementCorner.TopLeft)]
    public void APlacementPutAtAPlace_IsThere_MeasuredFromItsOwnCorner(PlacementCorner corner)
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId];
        var placement = new TitleBlockPlacement { Block = StandardTitleBlock.Create(), Corner = corner, OffsetXMm = 3, OffsetYMm = 4 };
        var box = frame.BoundsOf(placement);

        var moved = frame.PlacedAt(placement, new Point2(box.MinX - 10, box.MinY + 5));

        Assert.Equal(new Rect2(box.MinX - 10, box.MinY + 5, box.MaxX - 10, box.MaxY + 5), frame.BoundsOf(moved));
        Assert.Equal(placement, frame.PlacedAt(placement, new Point2(box.MinX, box.MinY)));
    }

    [Fact]
    public void AnArc_ReachesOnlyAsFarAsItTurns_AndACircleAsFarAsItsRadius()
    {
        var quarter = new ArcElement { Id = "a", X = 50, Y = 50, Radius = 10, StartDeg = 0, SweepDeg = 90 };
        var corners = quarter.Corners.ToList();

        Assert.Equal(60, corners.Max(c => c.X), 6);
        Assert.Equal(50, corners.Min(c => c.X), 6); // it never goes left of its centre
        Assert.Equal(60, corners.Max(c => c.Y), 6);
        Assert.Equal(-10, (quarter with { SweepDeg = -180 }).Corners.Min(c => c.Y) - 50, 6); // clockwise half: through 270 degrees
        Assert.Equal([(40.0, 40.0), (60.0, 60.0)], new CircleElement { Id = "c", X = 50, Y = 50, Radius = 10 }.Corners);
    }

    [Fact]
    public void TheNewKinds_SayTheirOwnStyleProblems()
    {
        Assert.Null(new PolylineElement { Id = "p", Points = [new Point2(0, 0), new Point2(5, 5)] }.StyleProblem);
        Assert.NotNull(new PolylineElement { Id = "p", Points = [new Point2(0, 0)] }.StyleProblem);
        Assert.NotNull(new CircleElement { Id = "c", X = 0, Y = 0, Radius = 0 }.StyleProblem);
        Assert.NotNull(new ArcElement { Id = "a", X = 0, Y = 0, Radius = 5, SweepDeg = 0 }.StyleProblem);
        Assert.NotNull(new ArcElement { Id = "a", X = 0, Y = 0, Radius = 5, SweepDeg = 400 }.StyleProblem);
    }

    [Fact]
    public void ACircleBeyondThePaper_IsOutside_ForTheValidator()
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with
        {
            Elements = [new CircleElement { Id = "c", X = 5, Y = 100, Radius = 10 }],
        };

        Assert.Contains(FrameValidator.Validate(frame), e => e.Code == "FRAME_ELEMENT_OUTSIDE");
    }
}
