// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Tests;

/// <summary>U3.1 slice a: the style table and how the renderer uses it (docs/ui VS-01, VS-03, VS-06, VS-07, VS-08, TB-14).</summary>
public sealed class DrawingStyleTests
{
    private const int Size = 200;
    private static readonly SheetTemplate Template = SheetTemplateDefaults.All[SheetTemplateDefaults.A4LandscapeId];
    private static readonly RenderOwner Owner = new(RenderOwnerKind.Wire, Guid.NewGuid());

    /// <summary>World and screen differ only by the zoom: the world point (0,0) is at the screen's centre.</summary>
    private static Viewport View(double zoom) => new(Point2.Origin, zoom, Size, Size);

    private static Scene Wire(params Point2[] points)
    {
        var xs = points.Select(p => p.X);
        var ys = points.Select(p => p.Y);
        return new Scene([new WireRenderItem
        {
            Owner = Owner,
            Bounds = new Rect2(xs.Min(), ys.Min(), xs.Max(), ys.Max()),
            Points = ValueList.From(points),
        }]);
    }

    private static SKBitmap Draw(SKColor background, Action<SKCanvas> draw)
    {
        var bitmap = new SKBitmap(Size, Size);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(background);
        draw(canvas);
        return bitmap;
    }

    /// <summary>How many pixels of the column through the centre differ from the background.</summary>
    private static int Thickness(SKBitmap bitmap, SKColor background) =>
        Enumerable.Range(0, Size).Count(y => bitmap.GetPixel(Size / 2, y) != background);

    [Fact]
    public void TheTable_HasVs01sValues()
    {
        Assert.Equal(SKColors.Black, DrawingStyle.Light.Frame);
        Assert.Equal(new SKColor(0x1F, 0x3A, 0x93), DrawingStyle.Light.Wire);
        Assert.Equal(new SKColor(0x7F, 0xA7, 0xFF), DrawingStyle.Dark.Wire);
        Assert.Equal(new SKColor(0x1E, 0x1E, 0x1E), DrawingStyle.Dark.Paper);
        Assert.Equal(new SKColor(0x12, 0x12, 0x12), DrawingStyle.Dark.Outside);
        Assert.Equal(0.5, DrawingStyle.Light.FrameWidthMm);
        Assert.Equal(0.35, DrawingStyle.Dark.WireWidthMm);
        Assert.Equal(0.25, DrawingStyle.Light.ZoneLineWidthMm);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFrame_FillsThePaper_AndLeavesTheOutside(bool dark)
    {
        var options = dark ? RenderOptions.Dark : RenderOptions.Default;
        var style = options.Style;
        var viewport = new Viewport(new Point2(Template.WidthMm / 2, Template.HeightMm / 2), Size * 0.8 / Template.WidthMm, Size, Size);

        using var bitmap = Draw(style.Outside, c => Renderer.DrawFrame(c, viewport, Template, new Sheet { Id = SheetId.New(), Number = 1, TemplateId = Template.Id }, options));

        Assert.Equal(style.Outside, bitmap.GetPixel(2, 2));
        var paper = viewport.WorldToScreen(new Point2(Template.WidthMm / 2 + 3, Template.HeightMm / 2 + 3));
        Assert.Equal(style.Paper, bitmap.GetPixel((int)paper.X, (int)paper.Y));
    }

    [Fact]
    public void AWire_IsTrueToScale_WithAOnePixelMinimum()
    {
        var wire = Wire(new Point2(-50, 0), new Point2(50, 0));

        using var close = Draw(SKColors.White, c => Renderer.DrawBase(c, View(20), wire));
        using var far = Draw(SKColors.White, c => Renderer.DrawBase(c, View(0.5), wire));

        Assert.InRange(Thickness(close, SKColors.White), 7, 9); // 0.35 mm at 20 px/mm = 7 px, plus its antialiased edges
        Assert.InRange(Thickness(far, SKColors.White), 1, 2); // 0.175 px would not show
    }

    [Fact]
    public void OnPaper_ThereIsNoMinimumWidth()
    {
        Assert.Equal(0f, RenderOptions.Print.MinStrokePixels);
        Assert.Same(DrawingStyle.Light, RenderOptions.Print.Style);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWire_HasTheColourOfTheTheme(bool dark)
    {
        var options = dark ? RenderOptions.Dark : RenderOptions.Default;

        using var bitmap = Draw(options.Style.Paper, c => Renderer.DrawBase(c, View(20), Wire(new Point2(-50, 0), new Point2(50, 0)), options));

        Assert.Equal(options.Style.Wire, bitmap.GetPixel(Size / 2, Size / 2));
    }

    [Fact]
    public void ASelectedWire_IsDrawnWiderInTheSelectionColour_NotBoxed()
    {
        var wire = Wire(new Point2(-4, -4), new Point2(4, 4)); // a diagonal: its bounds' corners are off the line
        var style = DrawingStyle.Light;

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawOverlay(c, View(20), wire, new HashSet<RenderOwner> { Owner }));

        Assert.Equal(style.Selection, bitmap.GetPixel(Size / 2, Size / 2));
        var corner = View(20).WorldToScreen(new Point2(-4, 4));
        Assert.Equal(SKColors.White, bitmap.GetPixel((int)corner.X + 1, (int)corner.Y + 1));
    }

    [Fact]
    public void WhenZoomedOut_TheHaloStaysVisible()
    {
        var wire = Wire(new Point2(-150, 0), new Point2(150, 0));

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawOverlay(c, View(0.5), wire, new HashSet<RenderOwner> { Owner }));

        Assert.InRange(Thickness(bitmap, SKColors.White), 3, 4); // 1 px + the 2 px minimum halo, not 0.325 px
    }

    [Fact]
    public void AWireJustOffScreen_StillShowsItsWidth()
    {
        // At 100 px/mm the view ends at y = 1 mm; the wire's 35 px line reaches 17.5 px either side of its centre, 10 px above the view.
        using var bitmap = Draw(SKColors.White, c => Renderer.DrawBase(c, View(100), Wire(new Point2(-5, 1.1), new Point2(5, 1.1))));

        Assert.Equal(DrawingStyle.Light.Wire, bitmap.GetPixel(Size / 2, 2));
    }

    [Fact]
    public void TheHaloOfAWireJustOffScreen_StillShows()
    {
        // 25 px above the view: its 35 px line does not reach the view, its 65 px halo does.
        var wire = Wire(new Point2(-5, 1.25), new Point2(5, 1.25));

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawOverlay(c, View(100), wire, new HashSet<RenderOwner> { Owner }));

        Assert.Equal(DrawingStyle.Light.Selection, bitmap.GetPixel(Size / 2, 2));
    }

    [Fact]
    public void ASelectedWire_GainsTheHaloOnItsOwnWidth()
    {
        var options = new RenderOptions { Style = DrawingStyle.Light with { WireWidthMm = 1.0 } };
        var wire = Wire(new Point2(-50, 0), new Point2(50, 0));

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawOverlay(c, View(20), wire, new HashSet<RenderOwner> { Owner }, options));

        Assert.InRange(Thickness(bitmap, SKColors.White), 26, 28); // (1 + 0.3) mm at 20 px/mm = 26 px, not the symbol's 13 px
    }

    [Fact]
    public void ALabel_IsBoundedByItsText_ForTheBoxOfItsHighlight()
    {
        var label = new SignalLabel { Id = SignalLabelId.New(), SignalName = "CAN_H", Position = new Point2(-5, 0) };
        var sheet = new Sheet { Id = SheetId.New(), Number = 1, TemplateId = Template.Id, Labels = ValueDictionary.FromValues([label], l => l.Id) };

        var scene = SceneBuilder.Build(sheet, Fixture.Empty(), TestParts.Catalog);

        var item = Assert.Single(scene.Items.OfType<LabelRenderItem>());
        Assert.Equal(5 * DrawingStyle.NoteHeightMm * 0.6, item.Bounds.Width, 6);
        Assert.Equal(DrawingStyle.NoteHeightMm, item.Bounds.Height, 6);
    }

    [Fact]
    public void ASelectedSymbol_WithOnlyText_IsStillMarked()
    {
        var symbol = new SymbolDef { Id = "text-only", Graphics = ValueList.From<Primitive>([new TextPrimitive(new Point2(-5, -5), "K1", 2)]) };
        var scene = new Scene([new SymbolRefRenderItem
        {
            Owner = Owner,
            Bounds = new Rect2(-5, -5, 5, 5),
            Symbol = symbol,
            Position = Point2.Origin,
            Rotation = Rotation.R0,
            Mirrored = false,
        }]);

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawOverlay(c, View(10), scene, new HashSet<RenderOwner> { Owner }));

        Assert.NotEqual(SKColors.White, bitmap.GetPixel(Size / 2, 50)); // the top of its bounds, an antialiased box
    }

    [Fact]
    public void ADragToTheRight_IsAWindow_ToTheLeft_ACrossing()
    {
        InteractionFrame Box(Point2 from, Point2 to)
        {
            var state = new InteractionState(View(10));
            state.ShowSelectionBox(from, to);
            return state.Snapshot();
        }

        using var window = Draw(SKColors.White, c => Renderer.DrawInteraction(c, View(10), Box(new Point2(-5, -5), new Point2(5, 5))));
        using var crossing = Draw(SKColors.White, c => Renderer.DrawInteraction(c, View(10), Box(new Point2(5, 5), new Point2(-5, -5))));

        var inside = window.GetPixel(Size / 2, Size / 2);
        Assert.True(inside.Blue > inside.Green && inside != SKColors.White); // light blue
        var crossed = crossing.GetPixel(Size / 2, Size / 2);
        Assert.True(crossed.Green > crossed.Blue && crossed != SKColors.White); // light green
        Assert.True(window.GetPixel(Size / 2, 50).Red < inside.Red); // the solid border at y = +5 mm is stronger than the fill
    }

    [Fact]
    public void ATwoPointPreviewOfAWire_IsALine_NotABox()
    {
        var state = new InteractionState(View(10)) { ToolPreview = [new Point2(-5, -5), new Point2(5, 5)] };

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawInteraction(c, View(10), state.Snapshot()));

        Assert.Equal(SKColors.White, bitmap.GetPixel(Size / 2, 50)); // where a box would have its top edge
    }

    [Fact]
    public void SettingAPathPreview_AfterABox_IsAPathAgain()
    {
        var state = new InteractionState(View(10));
        state.ShowSelectionBox(Point2.Origin, new Point2(1, 1));
        Assert.True(state.Snapshot().ToolPreviewIsBox);

        state.ToolPreview = [Point2.Origin, new Point2(1, 1)];

        Assert.False(state.Snapshot().ToolPreviewIsBox);
    }

    [Fact]
    public void TheCache_DrawsAgain_WhenTheThemeChanges()
    {
        using var cache = new BaseLayerCache();
        var wire = Wire(new Point2(-50, 0), new Point2(50, 0));
        var none = new HashSet<RenderOwner>();
        void Frame(RenderOptions options, SKColor expected)
        {
            using var bitmap = Draw(SKColors.White, c => cache.Draw(c, View(20), wire, null, null, none, options));
            Assert.Equal(expected, bitmap.GetPixel(Size / 2, Size / 2));
        }

        Frame(RenderOptions.Default, DrawingStyle.Light.Wire);
        Frame(RenderOptions.Default, DrawingStyle.Light.Wire); // now recorded
        Frame(RenderOptions.Dark, DrawingStyle.Dark.Wire);
        Frame(RenderOptions.Default, DrawingStyle.Light.Wire);
    }

    [Fact]
    public void TheHoveredItem_GetsALightOutline()
    {
        var wire = Wire(new Point2(-4, -4), new Point2(4, 4));
        var frame = InteractionFrame.Empty with { Hover = Owner };

        using var bitmap = Draw(SKColors.White, c => Renderer.DrawInteraction(c, View(20), frame, null, wire));

        var centre = bitmap.GetPixel(Size / 2, Size / 2);
        Assert.NotEqual(SKColors.White, centre);
        Assert.NotEqual(DrawingStyle.Light.Selection, centre); // lighter than a selection
    }

    [Fact]
    public void AScene_FindsWhatAnOwnerDraws()
    {
        var wire = Wire(new Point2(0, 0), new Point2(1, 1));

        Assert.Single(wire.ItemsOf(Owner));
        Assert.Empty(wire.ItemsOf(new RenderOwner(RenderOwnerKind.Wire, Guid.NewGuid())));
    }

    [Fact]
    public void TheSnapshot_CarriesTheHover()
    {
        var state = new InteractionState(View(1)) { Hover = Owner };

        Assert.Equal(Owner, state.Snapshot().Hover);
    }
}
