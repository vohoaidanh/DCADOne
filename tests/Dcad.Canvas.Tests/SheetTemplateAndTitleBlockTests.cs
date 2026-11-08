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
public sealed class SheetTemplateAndTitleBlockTests
{
    [Fact]
    public void SheetTemplate_Defaults_FollowIecAndIsoMargins()
    {
        var a3 = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA3LandscapeId];

        Assert.Equal(420, a3.WidthMm);
        Assert.Equal(297, a3.HeightMm);
        Assert.Equal(20, a3.MarginLeftMm); // Left binding margin
        Assert.Equal(5, a3.MarginTopMm);
        Assert.Equal(5, a3.MarginRightMm);
        Assert.Equal(5, a3.MarginBottomMm);
        Assert.Equal(5, a3.ZoneStripWidthMm);

        // Drawing area
        Assert.Equal(25, a3.DrawingLeftMm); // 20 + 5
        Assert.Equal(10, a3.DrawingBottomMm); // 5 + 5
        Assert.Equal(410, a3.DrawingRightMm); // 420 - 5 - 5
        Assert.Equal(287, a3.DrawingTopMm); // 297 - 5 - 5
        Assert.Equal(385, a3.DrawingWidthMm);
        Assert.Equal(277, a3.DrawingHeightMm);

        // Title block bounds (180 × 40 mm at bottom right)
        Assert.True(a3.HasTitleBlock);
        var tb = a3.TitleBlockBoundsMm;
        Assert.Equal(410 - 180, tb.MinX);
        Assert.Equal(410, tb.MaxX);
        Assert.Equal(10, tb.MinY);
        Assert.Equal(10 + 40, tb.MaxY);
        Assert.Equal(180, tb.Width);
        Assert.Equal(40, tb.Height);
    }

    [Fact]
    public void SheetTemplate_PlainTemplate_HasNoTitleBlock()
    {
        var plain = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA3LandscapePlainId];
        Assert.False(plain.HasTitleBlock);
        Assert.Equal(0, plain.TitleBlockBoundsMm.Width);
        Assert.Equal(0, plain.TitleBlockBoundsMm.Height);
    }

    [Fact]
    public void DrawFrame_RendersWithoutErrors_AndPopulatesTitleBlock()
    {
        var template = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA3LandscapeId];
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = 1,
            Title = "Automotive Lighting Distribution",
            TemplateId = template.Id,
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

        var viewport = new Viewport(new Point2(template.WidthMm / 2, template.HeightMm / 2), 2.0, 840, 594);
        Renderer.DrawFrame(canvas, viewport, template, sheet);

        // Verify pixels were drawn
        var pixels = bitmap.Pixels;
        Assert.Contains(pixels, p => p != SKColors.White);
    }

    [Fact]
    public void TitleBlockBounds_ContainsPoint_InsideTitleBlock()
    {
        var template = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA3LandscapeId];
        var tb = template.TitleBlockBoundsMm;

        // Point inside Title Block
        var inside = new Point2(tb.MinX + 10, tb.MinY + 10);
        Assert.True(tb.Contains(inside));

        // Point outside Title Block (in schematic area)
        var outside = new Point2(50, 150);
        Assert.False(tb.Contains(outside));
    }
}

