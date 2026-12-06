// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T3: scene building from sheet entities (docs/03-architecture.md section 4).</summary>
public sealed class SceneBuilderTests
{
    [Fact]
    public void Build_PlacedSymbol_EmitsSymbolRefAndPinMarkers()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(50, 50) }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var symbolRef = Assert.Single(scene.Items.OfType<SymbolRefRenderItem>());
        Assert.Equal(new Point2(50, 50), symbolRef.Position);
        var pins = scene.Items.OfType<PinMarkerRenderItem>().ToList();
        Assert.Equal(2, pins.Count);
        Assert.All(pins, p => Assert.True(p.Bounds.MinX >= 50 && p.Bounds.MinX <= 80));
    }

    [Fact]
    public void AnAutoWire_TakesTheRoutersPath_FromThePinsOnThePage()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 40), Rotation = Rotation.R90 }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "2"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
            }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var pins = scene.Items.OfType<PinMarkerRenderItem>().ToList();
        var from = pins.Single(p => p.Owner == EntityRef.Of(Sym(1)) && p.Pin.Pin == "2");
        var to = pins.Single(p => p.Owner == EntityRef.Of(Sym(2)) && p.Pin.Pin == "1");
        Assert.Equal(WireRouter.Opposite(Direction.Left), from.Direction);
        Assert.Equal(Direction.Down, to.Direction); // the left pin, turned 90 degrees counter-clockwise
        var wire = Assert.Single(scene.Items.OfType<WireRenderItem>());
        Assert.Equal(WireRouter.Route(from.Position, from.Direction, to.Position, to.Direction), wire.Points);
    }

    [Fact]
    public void AnOffSheetEnd_IsReachedAlongItsArrow()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "2"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "2")),
                End = new OffSheetAnchor(new Point2(100, 40), Direction.Right),
            }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var wire = Assert.Single(scene.Items.OfType<WireRenderItem>());
        Assert.Equal(new Point2(100, 40), wire.Points[^1]);
        Assert.True(wire.Points[^2].X < 100 && wire.Points[^2].Y == 40, "arrives moving right");
    }

    [Fact]
    public void Build_WireBetweenTwoSymbolPins_EmitsWireRenderItemAtPinPositions()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 0) }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
                Routing = WireRouting.Manual,
            }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var wire = Assert.Single(scene.Items.OfType<WireRenderItem>());
        Assert.Equal(2, wire.Points.Count);
        Assert.Equal(EntityRef.Of(W(1)), wire.Owner);
    }

    [Fact]
    public void Build_OffSheetWireEnd_EmitsOffSheetMarker()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new OffSheetAnchor(new Point2(200, 0), Direction.Right),
            }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var marker = Assert.Single(scene.Items.OfType<OffSheetMarkerRenderItem>());
        Assert.Equal(new Point2(200, 0), marker.Position);
        Assert.Single(scene.Items.OfType<WireRenderItem>());
    }

    [Fact]
    public void Build_WithCrossReferences_LabelsOffSheetEndsAndMultiSheetSymbols()
    {
        // E1 on sheets 1 and 2; wire 1 leaves sheet 1 at the right edge and arrives on sheet 2 at the left.
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(50, 100) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(100, 100) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(3), DeviceId = D(1), Position = new Point2(300, 100) }))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new OffSheetAnchor(new Point2(400, 100), Direction.Right),
            }))
            .Run(new AddWireGraphic(S(2), new WireGraphic
            {
                Id = Gr(2),
                WireId = W(1),
                Start = new OffSheetAnchor(new Point2(20, 100), Direction.Left),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
                Routing = WireRouting.Manual,
            }));
        var crossReferences = Dcad.Engine.CrossReferences.CrossReferenceBuilder.Build(doc, TestParts.Catalog);

        var sheet1 = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog, crossReferences: crossReferences);
        var sheet2 = SceneBuilder.Build(doc.Sheets[S(2)], doc, TestParts.Catalog, crossReferences: crossReferences);
        var plain = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var toSheet2 = Assert.Single(sheet1.Items.OfType<CrossReferenceRenderItem>(), t => t.Owner == EntityRef.Of(Gr(1)));
        Assert.StartsWith("2.", toSheet2.Text, StringComparison.Ordinal);
        Assert.True(toSheet2.Position.X > 400, "right-pointing break: text beyond the arrow");
        var toSheet1 = Assert.Single(sheet2.Items.OfType<CrossReferenceRenderItem>(), t => t.Owner == EntityRef.Of(Gr(2)));
        Assert.StartsWith("1.", toSheet1.Text, StringComparison.Ordinal);
        Assert.True(toSheet1.Position.X < 20, "left-pointing break: text before the arrow");

        // E1's symbol on sheet 1 lists its other location on sheet 2, and vice versa.
        Assert.StartsWith("2.", Assert.Single(sheet1.Items.OfType<CrossReferenceRenderItem>(), t => t.Owner == EntityRef.Of(Sym(1))).Text, StringComparison.Ordinal);
        Assert.StartsWith("1.", Assert.Single(sheet2.Items.OfType<CrossReferenceRenderItem>(), t => t.Owner == EntityRef.Of(Sym(3))).Text, StringComparison.Ordinal);
        Assert.Empty(plain.Items.OfType<CrossReferenceRenderItem>());
    }

    [Fact]
    public void Build_ExplicitSymbolId_UsesPartDefinedSymbolInsteadOfGenerating()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil", Position = Point2.Origin }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var symbolRef = Assert.Single(scene.Items.OfType<SymbolRefRenderItem>());
        Assert.Equal("coil", symbolRef.Symbol.Id);
    }

    [Fact]
    public void Build_PopulatesSpatialIndex_SoItemsAreQueryable()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(50, 50) }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var found = scene.Index.Query(new Rect2(0, 0, 200, 200)).ToList();
        Assert.Equal(scene.Items.Count, found.Count);
    }

    [Fact]
    public void BuildIncremental_AWire_RebuildsOnlyTheSheetsDrawingItsPins()
    {
        var before = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(0, 0) }));
        var previousScenes = new Dictionary<SheetId, Scene>
        {
            [S(1)] = SceneBuilder.Build(before.Sheets[S(1)], before, TestParts.Catalog),
            [S(2)] = SceneBuilder.Build(before.Sheets[S(2)], before, TestParts.Catalog),
        };

        var after = before.Run(new AddWire(NewWire(1, "1", new PinRef(D(1), "X1", "1"), new PinRef(D(1), "X1", "2"))));
        var result = SceneBuilder.BuildIncremental(after, ChangeSet.Compute(before, after), previousScenes, TestParts.Catalog);

        Assert.Equal(SceneBuilder.Build(after.Sheets[S(1)], after, TestParts.Catalog).Items, result[S(1)].Items);
        Assert.Same(previousScenes[S(2)], result[S(2)]);
    }

    [Fact]
    public void BuildIncremental_UnaffectedSheet_ReusesThePreviousScene()
    {
        var before = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }));

        var previousScenes = new Dictionary<SheetId, Scene>
        {
            [S(1)] = SceneBuilder.Build(before.Sheets[S(1)], before, TestParts.Catalog),
            [S(2)] = SceneBuilder.Build(before.Sheets[S(2)], before, TestParts.Catalog),
        };

        // Only sheet 2 changes (a new device added to it); sheet 1 should be untouched.
        var after = before
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(0, 0) }));
        var changes = ChangeSet.Compute(before, after);

        var result = SceneBuilder.BuildIncremental(after, changes, previousScenes, TestParts.Catalog);

        Assert.Same(previousScenes[S(1)], result[S(1)]);
        Assert.NotSame(previousScenes[S(2)], result[S(2)]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BuildIncremental_AlwaysEqualsFullRebuild(int scenario)
    {
        var before = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(0, 0) }));

        var previousScenes = new Dictionary<SheetId, Scene>
        {
            [S(1)] = SceneBuilder.Build(before.Sheets[S(1)], before, TestParts.Catalog),
            [S(2)] = SceneBuilder.Build(before.Sheets[S(2)], before, TestParts.Catalog),
        };

        var after = scenario switch
        {
            // No change at all.
            0 => before,
            // Move the symbol on sheet 1 (sheet 1 modified, sheet 2 untouched).
            1 => before.Run(new MoveSymbols(S(1), ValueList.From([Sym(1)]), new Point2(10, 0))),
            // Rename device 2's tag (not a sheet change, but sheet 2's rendering depends on the device).
            2 => before.Run(new RenameDeviceTag(D(2), "E2-renamed")),
            // Add a brand new sheet.
            3 => before.Run(new AddSheet(NewSheet(3, 3))),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };
        var changes = ChangeSet.Compute(before, after);

        var incremental = SceneBuilder.BuildIncremental(after, changes, previousScenes, TestParts.Catalog);

        foreach (var (sheetId, sheet) in after.Sheets)
        {
            var full = SceneBuilder.Build(sheet, after, TestParts.Catalog);
            var incrementalItems = incremental[sheetId].Items;
            Assert.Equal(full.Items, incrementalItems);
        }
    }

    [Fact]
    public void Build_SheetWithGraphicsAndStyledTexts_ProducesRenderItems()
    {
        var textId = TextNoteId.New();
        var labelId = SignalLabelId.New();
        var graphicId = SheetGraphicId.New();
        var doc = Empty()
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddText(S(1), new TextNote
            {
                Id = textId,
                Text = "High Voltage",
                Position = new Point2(100, 100),
                HeightMm = 5.0,
                Rotation = Rotation.R90,
                HAlign = Dcad.Core.Library.HorizontalAlign.Center,
                VAlign = Dcad.Core.Library.VerticalAlign.Middle,
                Bold = true,
                Italic = true,
                Framed = true,
            }))
            .Run(new AddLabel(S(1), new SignalLabel
            {
                Id = labelId,
                SignalName = "CAN_H",
                Position = new Point2(50, 50),
                HeightMm = 3.5,
                Rotation = Rotation.R180,
            }))
            .Run(new AddSheetGraphic(S(1), new SheetGraphic
            {
                Id = graphicId,
                Primitive = new Dcad.Core.Library.RectanglePrimitive(new Point2(10, 10), new Point2(40, 30))
                {
                    Style = new Dcad.Core.Library.PrimitiveStyle
                    {
                        Stroke = 0xFF0000,
                        StrokeWidthMm = 0.5,
                        Fill = 0x00FF00,
                        Dash = Dcad.Core.Library.DashStyle.Dash,
                    },
                },
            }));

        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog);

        var textItem = Assert.Single(scene.Items.OfType<TextRenderItem>());
        Assert.Equal("High Voltage", textItem.Text);
        Assert.Equal(Rotation.R90, textItem.Rotation);
        Assert.True(textItem.Bold);
        Assert.True(textItem.Italic);
        Assert.True(textItem.Framed);
        Assert.True(textItem.Bounds.Width > 0 && textItem.Bounds.Height > 0);

        var labelItem = Assert.Single(scene.Items.OfType<LabelRenderItem>());
        Assert.Equal("CAN_H", labelItem.Text);
        Assert.Equal(Rotation.R180, labelItem.Rotation);
        Assert.Equal(3.5, labelItem.HeightMm);

        var graphicItem = Assert.Single(scene.Items.OfType<SheetGraphicRenderItem>());
        Assert.Equal(EntityRef.Of(graphicId), graphicItem.Owner);
        Assert.Equal(new Rect2(10, 10, 40, 30), graphicItem.Bounds);
        Assert.Equal(0xFF0000u, graphicItem.Graphic.Primitive.Style?.Stroke);

        // Verify Renderer executes cleanly for base and overlay highlight
        using var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(800, 600));
        var viewport = new Viewport(new Point2(50, 50), 2.0, 800, 600);
        Renderer.DrawBase(surface.Canvas, viewport, scene);
        Renderer.DrawOverlay(surface.Canvas, viewport, scene, new HashSet<EntityRef> { EntityRef.Of(textId), EntityRef.Of(graphicId) });
    }

    [Fact]
    public void XR_CrossReferences_FormatAndUnresolved_AreSupported()
    {
        // 1. DrawingSettings format methods
        var settingsDot = new DrawingSettings { CrossReferenceFormat = DrawingSettings.XrefSheetDotZone };
        Assert.Equal("2.3B", settingsDot.FormatCrossReference(2, "3B"));

        var settingsSlash = new DrawingSettings { CrossReferenceFormat = DrawingSettings.XrefSheetSlashZone };
        Assert.Equal("2/3B", settingsSlash.FormatCrossReference(2, "3B"));

        var settingsEplan = new DrawingSettings { CrossReferenceFormat = DrawingSettings.XrefEplan };
        Assert.Equal("/2.3", settingsEplan.FormatCrossReference(2, "3B"));

        // 2. Unresolved off-sheet reference
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(20, 20) }))
            .Run(new AddWire(NewWire(1, "1009", Pin(1, "X1", "1"), Pin(1, "X1", "2"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new OffSheetAnchor(new Point2(100, 20), Direction.Right),
            }));

        var crossRefs = Dcad.Engine.CrossReferences.CrossReferenceBuilder.Build(doc, TestParts.Catalog);
        var scene = SceneBuilder.Build(doc.Sheets[S(1)], doc, TestParts.Catalog, crossReferences: crossRefs);

        var xrefItem = Assert.Single(scene.Items.OfType<CrossReferenceRenderItem>());
        Assert.Equal("?", xrefItem.Text);
        Assert.True(xrefItem.IsUnresolved);

        // Verify marker is present and renders without throwing
        var marker = Assert.Single(scene.Items.OfType<OffSheetMarkerRenderItem>());
        Assert.Equal(Direction.Right, marker.Direction);

        using var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(400, 300));
        var viewport = new Viewport(new Point2(50, 20), 1.0, 400, 300);
        Renderer.DrawBase(surface.Canvas, viewport, scene);
    }
}
