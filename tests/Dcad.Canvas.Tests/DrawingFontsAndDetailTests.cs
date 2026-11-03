// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using System.Text;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Tests;

/// <summary>U3.1 slice e: the embedded font and the level of detail (docs/ui VS-02, VS-10, CV-08, CV-09).</summary>
public sealed class DrawingFontsAndDetailTests
{
    private static readonly SheetTemplate Template = SheetTemplateDefaults.All[SheetTemplateDefaults.A4LandscapeId];
    private static readonly Sheet Sheet = new() { Id = SheetId.New(), Number = 1, TemplateId = Template.Id };
    private static readonly RenderOwner Owner = new(RenderOwnerKind.SymbolInstance, Guid.NewGuid());

    private static byte[] Pixels(Viewport viewport, Action<SKCanvas> draw)
    {
        using var bitmap = new SKBitmap((int)viewport.ScreenWidth, (int)viewport.ScreenHeight);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            draw(canvas);
        }

        return bitmap.Bytes;
    }

    private static Viewport WholePage(double zoom) =>
        new(new Point2(Template.WidthMm / 2, Template.HeightMm / 2), zoom, Template.WidthMm * zoom, Template.HeightMm * zoom);

    private static byte[] PdfOf(IReadOnlyList<RenderItem> items, RenderOptions? options = null)
    {
        using var pdf = new MemoryStream();
        PdfExporter.Export(pdf, Template, Sheet, new Scene(items), options);
        return pdf.ToArray();
    }

    [Fact]
    public void TheFont_IsTheEmbeddedInter_AndCoversVietnamese()
    {
        Assert.Equal("Inter", DrawingFonts.Regular.FamilyName);
        Assert.True(DrawingFonts.Regular.ContainsGlyphs("Ắắ Ặặ Ễễ Ộộ Ữữ Đđ Ơơ Ưư Rơ-le đèn pha"));
    }

    [Fact]
    public void ThePdf_CarriesTheFont()
    {
        var note = new TextRenderItem { Owner = Owner, Bounds = new Rect2(10, 10, 60, 13), Position = new Point2(10, 10), Text = "Rơ-le đèn pha", HeightMm = 3 };

        var pdf = Encoding.Latin1.GetString(PdfOf([note]));

        Assert.Contains("Inter", pdf, StringComparison.Ordinal);
        Assert.Contains("/FontFile", pdf, StringComparison.Ordinal); // the font itself, not only its name
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // options meant for the screen change nothing on paper
    public void ThePdf_LeavesNothingOutForItsSize(bool screenOptions)
    {
        // 1 mm text and a 2 mm symbol: below the screen's thresholds at a PDF's 2.83 pt per mm, and still on the page.
        var options = screenOptions ? RenderOptions.Default : null;
        var bounds = new Rect2(40, 40, 60, 42);
        var note = new TextRenderItem { Owner = Owner, Bounds = new Rect2(10, 10, 20, 11), Position = new Point2(10, 10), Text = "K1", HeightMm = 1 };
        var outline = new RectRenderItem { Owner = Owner, Bounds = bounds, Corner1 = new Point2(40, 40), Corner2 = new Point2(60, 42) };
        var symbol = new SymbolRefRenderItem
        {
            Owner = Owner,
            Bounds = bounds,
            Symbol = new SymbolDef { Id = "thin", Graphics = [.. Enumerable.Range(0, 20).Select(i => (Primitive)new LinePrimitive(new Point2(i, 0), new Point2(20 - i, 2)))] },
            Position = new Point2(40, 40),
            Rotation = Rotation.R0,
            Mirrored = false,
        };

        Assert.True(PdfOf([note], options).Length > PdfOf([], options).Length, "The small text is missing.");
        Assert.True(PdfOf([symbol], options).Length > PdfOf([outline], options).Length, "The small symbol is only its outline.");
    }

    [Theory]
    [InlineData(1, false)] // 3 mm labels at 1 px/mm = 3 px: too small to read, not drawn
    [InlineData(2, true)]
    public void TheFramesText_FollowsTheThreshold(double zoom, bool drawn)
    {
        var viewport = WholePage(zoom);

        var normal = Pixels(viewport, c => Renderer.DrawFrame(c, viewport, Template, Sheet));
        var invisibleText = RenderOptions.Default with { Style = RenderOptions.Default.Style with { Text = SKColors.Transparent } }; // not through the threshold under test
        var noText = Pixels(viewport, c => Renderer.DrawFrame(c, viewport, Template, Sheet, invisibleText));

        Assert.Equal(drawn, !normal.SequenceEqual(noText));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void TheTitleBlocksText_FollowsTheThreshold(double zoom, bool drawn)
    {
        var viewport = WholePage(zoom);

        // Two values of one field: the block's box stays the same, so the pixels differ only if its text is drawn.
        var first = Pixels(viewport, c => Renderer.DrawFrame(c, viewport, Template, WithTitle("A")));
        var second = Pixels(viewport, c => Renderer.DrawFrame(c, viewport, Template, WithTitle("B")));

        Assert.Equal(drawn, !first.SequenceEqual(second));

        static Sheet WithTitle(string value) => Sheet with
        {
            TitleBlock = ValueDictionary.Create([new KeyValuePair<string, string>(Template.TitleBlockFields[0], value)]),
        };
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0.9, false)]
    public void APinMarker_AppearsOnlyAboveItsZoom(double zoom, bool drawn)
    {
        var viewport = new Viewport(Point2.Origin, zoom, 40, 40);
        var pin = new PinMarkerRenderItem { Owner = Owner, Bounds = new Rect2(0, 0, 0, 0), Pin = new LocalPinRef("X1", "1"), Position = Point2.Origin };

        var pixels = Pixels(viewport, c => Renderer.DrawBase(c, viewport, new Scene([pin])));

        Assert.Equal(drawn, pixels.Any(b => b != 0xFF));
    }

    [Theory]
    [InlineData(1, true)] // 10 mm tall: 10 px, full detail
    [InlineData(0.5, false)] // 5 px, below the 6 px of VS-10: just its outline box
    public void ASymbol_DrawsItsDetail_OnlyAboveTheThreshold(double zoom, bool detail)
    {
        var viewport = new Viewport(new Point2(10, 5), zoom, 60, 40);
        var symbol = new SymbolRefRenderItem
        {
            Owner = Owner,
            Bounds = new Rect2(0, 0, 20, 10),
            Symbol = new SymbolDef { Id = "cross", Graphics = [new LinePrimitive(Point2.Origin, new Point2(20, 10))] },
            Position = Point2.Origin,
            Rotation = Rotation.R0,
            Mirrored = false,
        };

        var withLine = Pixels(viewport, c => Renderer.DrawBase(c, viewport, new Scene([symbol])));
        var box = Pixels(viewport, c => Renderer.DrawBase(c, viewport, new Scene([new RectRenderItem { Owner = Owner, Bounds = symbol.Bounds, Corner1 = Point2.Origin, Corner2 = new Point2(20, 10) }])));

        Assert.Equal(detail, !withLine.SequenceEqual(box));
    }

    [Fact]
    public void PanningA500SymbolPage_WithItsGrid_StaysWithinBudget()
    {
        // 500 symbols of 8 lines each, as the scene builder gives them, each with a pin, a text and a wire, spread over an A3 page.
        var symbolDef = new SymbolDef
        {
            Id = "bench",
            Graphics = [.. Enumerable.Range(0, 8).Select(line => (Primitive)new LinePrimitive(Point2.Origin, new Point2(10, line)))],
        };
        var items = new List<RenderItem>();
        for (var i = 0; i < 500; i++)
        {
            var at = new Point2(10 + (i % 25) * 16, 10 + (i / 25) * 14);
            var owner = new RenderOwner(RenderOwnerKind.SymbolInstance, Guid.NewGuid());
            items.Add(new SymbolRefRenderItem { Owner = owner, Bounds = new Rect2(at.X, at.Y, at.X + 10, at.Y + 7), Symbol = symbolDef, Position = at, Rotation = Rotation.R0, Mirrored = false });
            items.Add(new PinMarkerRenderItem { Owner = owner, Bounds = new Rect2(at.X, at.Y, at.X, at.Y), Pin = new LocalPinRef("X1", "1"), Position = at });
            items.Add(new TextRenderItem { Owner = owner, Bounds = new Rect2(at.X, at.Y - 3, at.X + 6, at.Y), Position = at, Text = "K" + i, HeightMm = 3 });
            items.Add(new WireRenderItem
            {
                Owner = new RenderOwner(RenderOwnerKind.Wire, Guid.NewGuid()),
                Bounds = new Rect2(at.X, at.Y, at.X + 16, at.Y),
                Points = ValueList.From([at, new Point2(at.X + 16, at.Y)]),
            });
        }

        var scene = new Scene(items);
        var a3 = SheetTemplateDefaults.All[SheetTemplateDefaults.A3LandscapeId];
        var options = RenderOptions.Default with { GridStepMm = 2.5 };
        using var bitmap = new SKBitmap(1920, 1080);
        using var canvas = new SKCanvas(bitmap);
        var none = new HashSet<RenderOwner>();
        var view = new Viewport(new Point2(a3.WidthMm / 2, a3.HeightMm / 2), 4, 1920, 1080);
        BaseLayerCache.DrawLayers(canvas, view, scene, a3, Sheet, none, options); // warm up

        const int frames = 30;
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < frames; i++)
        {
            BaseLayerCache.DrawLayers(canvas, view with { Center = new Point2(view.Center.X + i, view.Center.Y) }, scene, a3, Sheet, none, options);
        }

        timer.Stop();
        var perFrame = timer.Elapsed.TotalMilliseconds / frames;
        Console.WriteLine($"Pan frame, 500 symbols with the grid, 1920 x 1080: {perFrame:F1} ms");

        // CV-09's 50 fps (20 ms) holds on a dev machine; a shared runner can be slower, so, as for the other budgets in this
        // project, this bound only catches a large regression. The printed time is the one to compare with CV-09.
        Assert.True(perFrame < 100, $"A pan frame took {perFrame:F1} ms");
    }
}
