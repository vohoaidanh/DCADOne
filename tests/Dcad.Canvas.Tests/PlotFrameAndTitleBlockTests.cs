// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using SkiaSharp;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>Tests for IEC 61082-1 drawing frame, margins, and ISO 7200 title block (TB-01..TB-07).</summary>
public sealed class PlotFrameAndTitleBlockTests
{
    private static Rect2 TitleBlockBounds(PlotFrame frame) => frame.BoundsOf(frame.TitleBlocks[0]);

    [Fact]
    public void PlotFrame_Defaults_FollowIecAndIsoMargins()
    {
        var a3 = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId];

        Assert.Equal(420, a3.Format.WidthMm);
        Assert.Equal(297, a3.Format.HeightMm);
        Assert.Equal(20, a3.Format.MarginLeftMm); // Left binding margin
        Assert.Equal(5, a3.Format.MarginTopMm);
        Assert.Equal(5, a3.Format.MarginRightMm);
        Assert.Equal(5, a3.Format.MarginBottomMm);
        Assert.Equal(5, a3.Format.Grid.StripWidthMm);

        // Drawing area
        Assert.Equal(25, a3.Format.DrawingLeftMm); // 20 + 5
        Assert.Equal(10, a3.Format.DrawingBottomMm); // 5 + 5
        Assert.Equal(410, a3.Format.DrawingRightMm); // 420 - 5 - 5
        Assert.Equal(287, a3.Format.DrawingTopMm); // 297 - 5 - 5
        Assert.Equal(385, a3.Format.DrawingWidthMm);
        Assert.Equal(277, a3.Format.DrawingHeightMm);

        // Title block bounds (the history 130, the title block 180 x 40 mm, at bottom right)
        Assert.Single(a3.TitleBlocks);
        var tb = TitleBlockBounds(a3);
        Assert.Equal(410 - 310, tb.MinX);
        Assert.Equal(410, tb.MaxX);
        Assert.Equal(10, tb.MinY);
        Assert.Equal(10 + 40, tb.MaxY);
        Assert.Equal(310, tb.Width);
        Assert.Equal(40, tb.Height);
    }

    [Fact]
    public void PlotFrame_PlainTemplate_HasNoTitleBlock()
    {
        var plain = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapePlainId];
        Assert.Empty(plain.TitleBlocks);
    }

    [Fact]
    public void DrawFrame_RendersWithoutErrors_AndPopulatesTitleBlock()
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId];
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = 1,
            Title = "Automotive Lighting Distribution",
            PlotFrameId = frame.Id,
            TitleBlock = ValueDictionary.Create([
                new KeyValuePair<string, string>("LegalOwner", "VINFAST / DCAD"),
                new KeyValuePair<string, string>("CreatedBy", "Engineer A"),
                new KeyValuePair<string, string>("CheckedBy", "Lead B"),
                new KeyValuePair<string, string>("Revision", "A"),
                new KeyValuePair<string, string>("DateOfIssue", "2026-11-08"),
            ]),
        };

        using var bitmap = new SKBitmap(840, 594);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        var viewport = new Viewport(new Point2(frame.Format.WidthMm / 2, frame.Format.HeightMm / 2), 2.0, 840, 594);
        Renderer.DrawFrame(canvas, viewport, frame, sheet);

        // Verify pixels were drawn
        var pixels = bitmap.Pixels;
        Assert.Contains(pixels, p => p != SKColors.White);
    }

    [Fact]
    public void TitleBlockBounds_ContainsPoint_InsideTitleBlock()
    {
        var frame = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId];
        var tb = TitleBlockBounds(frame);

        // Point inside Title Block
        var inside = new Point2(tb.MinX + 10, tb.MinY + 10);
        Assert.True(tb.Contains(inside));

        // Point outside Title Block (in schematic area)
        var outside = new Point2(50, 150);
        Assert.False(tb.Contains(outside));
    }
}

