// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>CR-34 T1: a template's blocks are data - where they sit, what the standard title block is made of.</summary>
public sealed class PageBlockTests
{
    private static SheetTemplate A3(params PageBlock[] blocks) => SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId] with { Blocks = [.. blocks] };

    private static CellBlock Box(BlockAnchor anchor, double x = 0, double y = 0) =>
        new() { Id = "box", Width = 60, Height = 20, Anchor = anchor, OffsetXMm = x, OffsetYMm = y };

    [Theory]
    [InlineData(BlockAnchor.BottomRight, 350, 10)]
    [InlineData(BlockAnchor.BottomLeft, 25, 10)]
    [InlineData(BlockAnchor.TopRight, 350, 267)]
    [InlineData(BlockAnchor.TopLeft, 25, 267)]
    public void ABlock_SitsAgainstItsCornerOfTheDrawingArea(BlockAnchor anchor, double minX, double minY)
    {
        var template = A3();
        var bounds = template.BoundsOf(Box(anchor));

        Assert.Equal((minX, minY, minX + 60, minY + 20), (bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));
    }

    [Fact]
    public void AnOffset_MovesTheBlockInsideTheDrawingArea_FromItsAnchorCorner()
    {
        var template = A3();

        var fromBottomRight = template.BoundsOf(Box(BlockAnchor.BottomRight, x: 10, y: 40));
        var fromTopLeft = template.BoundsOf(Box(BlockAnchor.TopLeft, x: 10, y: 40));

        Assert.Equal((340.0, 50.0), (fromBottomRight.MinX, fromBottomRight.MinY));
        Assert.Equal((35.0, 227.0), (fromTopLeft.MinX, fromTopLeft.MinY));
    }

    [Fact]
    public void ATemplateWithNoBlocks_HasTheStandardTitleBlock_AtItsCorner()
    {
        var template = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId];

        var block = Assert.Single(template.EffectiveBlocks);
        Assert.Equal(PageBlockRoles.TitleBlock, block.Role);
        Assert.Equal(template.BoundsOf(block), template.TitleBlockBoundsMm);
        Assert.Equal((180.0, 40.0), (block.WidthMm, block.HeightMm));
    }

    [Fact]
    public void APlainTemplate_HasNoBlocks_AndNoTitleBlockBounds()
    {
        var plain = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapePlainId];

        Assert.Empty(plain.EffectiveBlocks);
        Assert.Equal(0, plain.TitleBlockBoundsMm.Width);
    }

    [Fact]
    public void ATemplateWithBlocksOfItsOwn_IsDrawnFromThemAlone()
    {
        var template = A3(Box(BlockAnchor.TopLeft));

        Assert.Equal(["box"], template.EffectiveBlocks.Select(b => b.Id));
        Assert.Equal(0, template.TitleBlockBoundsMm.Width); // none of them is the title block
    }

    [Fact]
    public void TheStandardBlock_ScalesToTheTemplate_AndKeepsItsCellsInsideIt()
    {
        var small = StandardTitleBlock.Create(175, 35);

        Assert.Equal(10, small.Cells.Count);
        Assert.Equal(9, small.Lines.Count);
        Assert.All(small.Cells, c =>
        {
            Assert.InRange(c.X, 0, 175);
            Assert.InRange(c.Y, 0, 35);
            Assert.True(c.X + c.Width <= 175 + 1e-9 && c.Y + c.Height <= 35 + 1e-9, $"{c.CaptionKey} leaves the block");
        });
        var company = small.Cells.Single(c => c.CaptionKey == "LegalOwner");
        Assert.Equal((0.0, 0.0), (company.X, company.Y)); // top left, as a form
    }

    [Fact]
    public void ABlockAt_IsTheOneOnTop()
    {
        var lower = Box(BlockAnchor.BottomLeft) with { Id = "lower" };
        var upper = Box(BlockAnchor.BottomLeft) with { Id = "upper" };
        var template = A3(lower, upper);

        Assert.Equal("upper", template.BlockAt(new Point2(30, 15))?.Id);
        Assert.Null(template.BlockAt(new Point2(200, 150)));
    }

    [Fact]
    public void ATableBlock_IsAsHighAsItsHeaderAndRows_AndAsWideAsItsColumns()
    {
        var table = new TableBlock
        {
            Id = "rev",
            Source = TableBlock.RevisionsSource,
            Rows = 4,
            RowHeightMm = 5,
            HeaderHeightMm = 7,
            Columns = [new TableColumn { WidthMm = 10, Value = "{row.rev}" }, new TableColumn { WidthMm = 90, Value = "{row.description}" }],
        };

        Assert.Equal((100.0, 27.0), (table.WidthMm, table.HeightMm));
    }

    [Fact]
    public void TheValidator_RefusesABlockOffThePaper_AndATableWithTooManyRows()
    {
        var offPaper = A3(Box(BlockAnchor.BottomRight, y: 5000));
        var negative = A3(Box(BlockAnchor.BottomRight, x: -10));
        var huge = A3(new TableBlock { Id = "t", Source = TableBlock.RevisionsSource, Rows = 2_000_000_000, Columns = [new TableColumn { WidthMm = 50, Value = "x" }] });
        var fine = A3(Box(BlockAnchor.BottomRight, y: 40));

        Assert.Contains(TemplateValidator.Validate(offPaper), e => e.Code == "TEMPLATE_BLOCK_TOO_BIG");
        Assert.Contains(TemplateValidator.Validate(negative), e => e.Code == "TEMPLATE_BLOCK_TOO_BIG");
        Assert.Contains(TemplateValidator.Validate(huge), e => e.Code is "TEMPLATE_TABLE_ROWS" or "TEMPLATE_BLOCK_TOO_BIG");
        Assert.Empty(TemplateValidator.Validate(fine));
    }

    [Fact]
    public void SetSheetTemplate_RefusesATemplateThatCannotBeDrawn_AndKeepsTheProject()
    {
        var store = new Dcad.Core.Commands.DocumentStore(ProjectDocument.Create("T", DateTimeOffset.UnixEpoch), new Dcad.Core.Commands.CommandContext(TestParts.Catalog));
        var before = store.Current;

        var refused = store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(A3(Box(BlockAnchor.BottomRight, y: 5000))));

        Assert.False(refused.Succeeded);
        Assert.Same(before, store.Current);
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(A3(Box(BlockAnchor.BottomRight, y: 40)))).Succeeded);
    }

    [Fact]
    public void TheStandardTitleBlock_IsMadeOncePerSize()
    {
        Assert.Same(StandardTitleBlock.Create(180, 40), StandardTitleBlock.Create(180, 40));
        Assert.NotSame(StandardTitleBlock.Create(180, 40), StandardTitleBlock.Create(175, 35));
        var template = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId];
        Assert.Same(template.EffectiveBlocks[0], template.EffectiveBlocks[0]);
    }
}

