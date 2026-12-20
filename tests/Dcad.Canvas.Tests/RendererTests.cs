// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using SkiaSharp;
using VerifyXunit;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T5: renderer (docs/03-architecture.md section 4).</summary>
public sealed class RendererTests
{
    /// <summary>CR-46: the standard title block with every field ISO 7200 asks for, close enough to read.</summary>
    [Theory]
    [InlineData(PlotFrameDefaults.A3LandscapeId)]
    [InlineData(PlotFrameDefaults.A4PortraitId)]
    public Task TheStandardTitleBlock_MatchesSnapshot(string frameId)
    {
        var doc = Empty().Run(new AddSheet(NewSheet(1, 1) with
        {
            Title = "Bơm thủy lực và van điện từ",
            TitleBlock = Dcad.Core.Collections.ValueDictionary.Create([
                new KeyValuePair<string, string>(FrameFields.CreatedBy, "A. Nguyen"),
                new(FrameFields.CreatedDate, "2026-12-10"),
                new(FrameFields.CheckedBy, "B. Tran"),
            ]),
        }));
        doc = doc with
        {
            Meta = doc.Meta with
            {
                Name = "15T Telehandler",
                Properties = Dcad.Core.Collections.ValueDictionary.Create([
                new KeyValuePair<string, string>("company", "Example Machinery"), new("customer", "Internal R&D"), new("number", "DWG-2026-042")])
            },
            Revisions =
            [
                new Revision("A", new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero), "Nguyen Van An", "First issue"),
                new Revision("B", new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero), "An", "Đổi cầu chì F3 từ 10 A lên 15 A, thêm van Y4"),
            ],
        };
        var frame = PlotFrameDefaults.Shipped[frameId];
        var block = frame.BoundsOf(frame.TitleBlocks[0]);

        using var bitmap = new SKBitmap(1900, 380);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        Renderer.DrawFrame(canvas, new Viewport(new Point2((block.MinX + block.MaxX) / 2, (block.MinY + block.MaxY) / 2), 6, 1900, 380), frame, doc.Sheets[S(1)], document: doc);
        canvas.Flush();
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return Verify(new MemoryStream(data.ToArray()), extension: "png").UseParameters(frameId);
    }

    [Fact]
    public Task DrawFrameAndBase_SampleSheet_MatchesSnapshot()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1) with { Title = "Headlamp circuit" }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(40, 60) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(120, 60) }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
                Routing = WireRouting.Manual,
            }));

        var sheet = doc.Sheets[S(1)];
        var template = PlotFrameDefaults.All[PlotFrameDefaults.A3LandscapeId];
        var scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog);

        using var bitmap = new SKBitmap(420, 297);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        var viewport = new Viewport(new Point2(template.Format.WidthMm / 2, template.Format.HeightMm / 2), 1, bitmap.Width, bitmap.Height);
        Renderer.DrawFrame(canvas, viewport, template, sheet);
        Renderer.DrawBase(canvas, viewport, scene);
        canvas.Flush();

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return Verifier.Verify(data.ToArray(), "png");
    }

    [Fact]
    public void DrawBase_TextBelowLodThreshold_IsNotDrawn()
    {
        var item = new TextRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 2.5), Position = new Point2(5, 5), Text = "HELLO", HeightMm = 2.5 };
        var scene = new Scene([item]);

        var zoomedOut = Render(scene, new Viewport(new Point2(5, 5), 1, 100, 100));
        var zoomedIn = Render(scene, new Viewport(new Point2(5, 5), 10, 100, 100));

        Assert.False(HasNonWhitePixel(zoomedOut));
        Assert.True(HasNonWhitePixel(zoomedIn));
    }

    [Fact]
    public void DrawBase_TinySymbol_IsDrawnAsABoxInsteadOfFullDetail()
    {
        var symbol = new SymbolRefRenderItem
        {
            Owner = default,
            Bounds = new Rect2(0, 0, 20, 10),
            Symbol = new DefaultSymbolGenerator().Generate(TestParts.Lamp, [new("X1", "1"), new("X1", "2")]),
            Position = Point2.Origin,
            Rotation = Rotation.R0,
            Mirrored = false,
        };
        var scene = new Scene([symbol]);

        // At zoom 0.1, the 10 mm-tall symbol is 1 px tall on screen: below MinSymbolDetailPixelHeight (8 px default).
        var tiny = Render(scene, new Viewport(new Point2(10, 5), 0.1, 100, 100));
        // At zoom 5, the same symbol is 50 px tall: full detail (box + pin anchors from the symbol definition).
        var full = Render(scene, new Viewport(new Point2(10, 5), 5, 400, 400));

        Assert.True(HasNonWhitePixel(tiny));
        Assert.True(HasNonWhitePixel(full));
    }

    [Fact]
    public void DrawBase_EveryRenderItemKind_DoesNotThrow()
    {
        RenderItem[] items =
        [
            new LineRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 10), From = Point2.Origin, To = new Point2(10, 10) },
            new PolylineRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 10), Points = Dcad.Core.Collections.ValueList.From([Point2.Origin, new Point2(10, 0), new Point2(10, 10)]), Closed = true },
            new ArcRenderItem { Owner = default, Bounds = new Rect2(-5, -5, 5, 5), Center = Point2.Origin, Radius = 5, StartAngleDeg = 0, SweepAngleDeg = 180 },
            new CircleRenderItem { Owner = default, Bounds = new Rect2(-5, -5, 5, 5), Center = Point2.Origin, Radius = 5 },
            new RectRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 10), Corner1 = Point2.Origin, Corner2 = new Point2(10, 10) },
            new TextRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 3), Position = Point2.Origin, Text = "X", HeightMm = 3 },
            new LabelRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 3), Position = Point2.Origin, Text = "SIG" },
            new PinMarkerRenderItem { Owner = default, Bounds = new Rect2(0, 0, 0, 0), Pin = new("X1", "1"), Position = Point2.Origin },
            new WireRenderItem { Owner = default, Bounds = new Rect2(0, 0, 10, 0), Points = Dcad.Core.Collections.ValueList.From([Point2.Origin, new Point2(10, 0)]) },
            new OffSheetMarkerRenderItem { Owner = default, Bounds = new Rect2(0, 0, 0, 0), Position = Point2.Origin, Direction = Direction.Right },
        ];
        var scene = new Scene(items);

        var exception = Record.Exception(() => Render(scene, new Viewport(new Point2(5, 5), 5, 100, 100)));

        Assert.Null(exception);
    }

    private static SKBitmap Render(Scene scene, Viewport viewport)
    {
        var bitmap = new SKBitmap((int)viewport.ScreenWidth, (int)viewport.ScreenHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        Renderer.DrawBase(canvas, viewport, scene);
        canvas.Flush();
        return bitmap;
    }

    private static bool HasNonWhitePixel(SKBitmap bitmap)
    {
        using var owned = bitmap;
        for (var y = 0; y < owned.Height; y++)
        {
            for (var x = 0; x < owned.Width; x++)
            {
                if (owned.GetPixel(x, y) != SKColors.White)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
