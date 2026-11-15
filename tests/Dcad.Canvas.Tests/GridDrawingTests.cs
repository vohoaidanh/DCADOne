// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Tests;

/// <summary>U3.1 slice c: the grid on the paper (docs/ui CV-04).</summary>
public sealed class GridDrawingTests
{
    private static readonly SheetTemplate Template = SheetTemplateDefaults.All[SheetTemplateDefaults.A4LandscapeId];
    private static readonly RenderOptions WithGrid = RenderOptions.Default with { GridStepMm = 2.5 };

    private static (int Minor, int Major) Dots(Viewport viewport, RenderOptions options)
    {
        using var bitmap = new SKBitmap((int)viewport.ScreenWidth, (int)viewport.ScreenHeight);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            Renderer.DrawGrid(canvas, viewport, Template, options);
        }

        var pixels = bitmap.Pixels;
        return (pixels.Count(p => p == options.Style.GridDot), pixels.Count(p => p == options.Style.GridMajorDot));
    }

    [Theory]
    [InlineData(2.5, 4, 1)] // 10 px apart: every dot
    [InlineData(2.5, 2, 2)] // 5 px: every 2nd
    [InlineData(2.5, 0.7, 5)]
    [InlineData(2.5, 0.3, 20)] // 0.75 px: every 20th, not every one in a fog
    [InlineData(1, 8, 1)]
    public void Thinning_KeepsDotsAtLeast8PixelsApart(double step, double zoom, int expected)
    {
        var every = Renderer.GridThinning(step, zoom);

        Assert.Equal(expected, every);
        Assert.True(step * every * zoom >= Renderer.MinGridSpacingPixels);
    }

    [Fact]
    public void ABoard_HasLinesEveryFiveSteps_AndACrossAtTheOrigin()
    {
        var viewport = new Viewport(Point2.Origin, 4, 400, 400); // 4 px per mm, the origin in the middle
        var options = WithGrid with { Board = true };
        using var bitmap = new SKBitmap(400, 400);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            BaseLayerCache.DrawLayers(canvas, viewport, null, null, null, new HashSet<EntityRef>(), options); // D-94
        }

        Assert.Contains(Enumerable.Range(198, 5), y => bitmap.GetPixel(205, y) == options.Style.GridMajorDot); // the cross
        var line = Enumerable.Range(248, 5).Single(x => bitmap.GetPixel(x, 120) != SKColors.White); // 12.5 mm = 50 px
        Assert.NotEqual(SKColors.White, bitmap.GetPixel(line, 330));
        Assert.Equal(SKColors.White, bitmap.GetPixel(231, 121)); // between lines and off the dots
    }

    [Fact]
    public void WithNoStep_NothingIsDrawn()
    {
        var viewport = new Viewport(new Point2(50, 50), 4, 200, 200);

        Assert.Equal((0, 0), Dots(viewport, RenderOptions.Default));
    }

    [Fact]
    public void EveryTenthStep_IsStronger_AndTheDotsFollowTheStep()
    {
        var viewport = new Viewport(new Point2(50, 50), 4, 400, 400); // 100 x 100 mm in view

        var (minor, major) = Dots(viewport, WithGrid);

        // 41 x 41 dots at 2.5 mm, of which 5 x 5 fall on a 25 mm multiple (the far edges land just off the bitmap).
        Assert.InRange(major, 16, 25);
        Assert.InRange(minor, (41 * 41) - 25 - 80, (41 * 41) - 25 + 80);
    }

    [Fact]
    public void TheGrid_IsOnThePaperOnly()
    {
        var far = new Viewport(new Point2(-1000, -1000), 4, 200, 200);

        Assert.Equal((0, 0), Dots(far, WithGrid));

        var corner = new Viewport(Point2.Origin, 4, 200, 200); // the paper's corner at the view's centre
        using var bitmap = new SKBitmap(200, 200);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            Renderer.DrawGrid(canvas, corner, Template, WithGrid);
        }

        for (var x = 0; x < 95; x++)
        {
            Assert.Equal(SKColors.White, bitmap.GetPixel(x, 50)); // left of the paper
        }
    }

    [Fact]
    public void ZoomedOutFar_TheDotsStayFew()
    {
        var viewport = new Viewport(new Point2(148, 105), Viewport.MinZoom, 400, 400);

        var (minor, major) = Dots(viewport, WithGrid);

        Assert.True(minor + major < 400 * 400 / 64 + 1);
    }

    [Fact]
    public void TheFrame_IsDrawnOverTheGrid()
    {
        var viewport = new Viewport(new Point2(20, 50), 4, 400, 400);
        var sheet = new Sheet { Id = SheetId.New(), Number = 1, TemplateId = Template.Id };
        using var bitmap = new SKBitmap(400, 400);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            Renderer.DrawFrame(canvas, viewport, Template, sheet, WithGrid);
        }

        Assert.Contains(WithGrid.Style.GridDot, bitmap.Pixels); // the frame brings the grid along

        var onBorder = viewport.WorldToScreen(new Point2(0, 25)); // a major dot, on the sheet's border
        Assert.NotEqual(WithGrid.Style.GridMajorDot, bitmap.GetPixel((int)onBorder.X, (int)onBorder.Y));
    }

    [Fact]
    public void ThePdf_HasNoGrid()
    {
        Assert.Null(RenderOptions.Print.GridStepMm);
    }

    [Theory]
    [InlineData(Interaction.SnapKind.Pin, true)]
    [InlineData(Interaction.SnapKind.Endpoint, false)]
    public void APinMarker_IsASquare_AWireEndACircle(Interaction.SnapKind kind, bool cornerPainted)
    {
        var viewport = new Viewport(Point2.Origin, 1, 40, 40);
        using var bitmap = new SKBitmap(40, 40);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            var frame = Interaction.InteractionFrame.Empty with { Snap = new Interaction.SnapResult(Point2.Origin, kind, null) };
            Renderer.DrawInteraction(canvas, viewport, frame);
        }

        Assert.Equal(cornerPainted, bitmap.GetPixel(25, 25) != SKColors.White); // the square's corner, outside the circle
    }
}
