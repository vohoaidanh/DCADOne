// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using SkiaSharp;
using Xunit;

namespace Dcad.App.Tests;

public sealed class ExportSampleSchematicTests
{
    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }

    /// <summary>
    /// DCAD_EXPORT_SAMPLES=1 keeps the files in samples/output (git-ignored) for a visual check;
    /// otherwise a test run never writes into the repository.
    /// </summary>
    private static string OutputDir(string root)
    {
        var dir = Environment.GetEnvironmentVariable("DCAD_EXPORT_SAMPLES") == "1"
            ? Path.Combine(root, "samples", "output")
            : Path.Combine(Path.GetTempPath(), "dcad-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void Export_HeadlampSample_To_Png_And_Pdf()
    {
        var root = FindRepoRoot();
        var samplePath = Path.Combine(root, "samples", "headlamp.dcad");
        var libraryPath = Path.Combine(root, "library");
        var outputDir = OutputDir(root);

        var libraryStore = LibraryStore.Load([Path.Combine(root, "tests", "TestLibrary"), libraryPath]);
        var catalog = new InMemoryPartCatalog(libraryStore.Parts, libraryStore.Symbols);
        var loaded = ProjectStorage.Load(samplePath);
        var doc = loaded.Document;

        Assert.NotEmpty(doc.Sheets);

        foreach (var sheet in doc.Sheets.Values.OrderBy(s => s.Number))
        {
            var template = PlotFrameDefaults.All.TryGetValue(sheet.PlotFrameId, out var t)
                ? t
                : PlotFrameDefaults.All[PlotFrameDefaults.A3LandscapeId];

            var scene = SceneBuilder.Build(sheet, doc, catalog);

            // 1. Export PDF
            var pdfPath = Path.Combine(outputDir, $"headlamp-sheet{sheet.Number}.pdf");
            using (var pdfStream = File.Create(pdfPath))
            {
                PdfExporter.Export(pdfStream, template, sheet, scene);
            }
            Assert.True(File.Exists(pdfPath) && new FileInfo(pdfPath).Length > 0);

            // 2. Export High-Res PNG (4 pixels per mm)
            var scale = 4.0f;
            var widthPx = (int)(template.Format.WidthMm * scale);
            var heightPx = (int)(template.Format.HeightMm * scale);

            using var bitmap = new SKBitmap(widthPx, heightPx);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);

            var viewport = new Viewport(
                new Point2(template.Format.WidthMm / 2, template.Format.HeightMm / 2),
                scale,
                widthPx,
                heightPx);

            Renderer.DrawFrame(canvas, viewport, template, sheet);
            Renderer.DrawBase(canvas, viewport, scene);
            canvas.Flush();

            var pngPath = Path.Combine(outputDir, $"headlamp-sheet{sheet.Number}.png");
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            using (var pngStream = File.Create(pngPath))
            {
                data.SaveTo(pngStream);
            }
            Assert.True(File.Exists(pngPath) && new FileInfo(pngPath).Length > 0);
        }
    }

    /// <summary>
    /// The S2c trial drawing (samples/machine-24v.dcad, reference parts): DRC finds no error, every relay coil shows its
    /// contact image, and each page exports to PDF and PNG (kept in samples/output with DCAD_EXPORT_SAMPLES=1).
    /// </summary>
    [Fact]
    public void Export_MachineSample_ChecksAndDraws_EveryPage()
    {
        var root = FindRepoRoot();
        var outputDir = OutputDir(root);
        var libraryStore = LibraryStore.Load([Path.Combine(root, "tests", "TestLibrary"), Path.Combine(root, "library")]);
        var catalog = new InMemoryPartCatalog(libraryStore.Parts, libraryStore.Symbols);
        var doc = ProjectStorage.Load(Path.Combine(root, "samples", "machine-24v.dcad")).Document;

        var issues = Dcad.Sdk.Drc.DrcRunner.Run(new Dcad.Sdk.Drc.DrcContext(doc, Dcad.Engine.DerivedModel.For(doc, catalog), catalog), Dcad.Plugins.DrcBasic.BasicDrcRules.All);
        Assert.DoesNotContain(issues, i => i.Severity == Dcad.Sdk.Drc.DrcSeverity.Error);
        File.WriteAllLines(Path.Combine(outputDir, "machine-24v-drc.txt"), issues.Select(i => $"{i.Severity} {i.RuleId} {i.Message}"));

        var references = Dcad.Engine.CrossReferences.CrossReferenceBuilder.Build(doc, catalog);
        var coilImages = references.DeviceReferences.Where(r => r.Contacts.Count > 0).ToList();
        Assert.Equal(3, coilImages.Count); // K1 (start), K2 (beacon), K3 (safety relay supply)

        foreach (var sheet in doc.Sheets.Values.OrderBy(s => s.Number))
        {
            var template = PlotFrameDefaults.All.TryGetValue(sheet.PlotFrameId, out var t) ? t : PlotFrameDefaults.All[PlotFrameDefaults.A3LandscapeId];
            var scene = SceneBuilder.Build(sheet, doc, catalog, crossReferences: references);
            using (var pdf = File.Create(Path.Combine(outputDir, $"machine-24v-sheet{sheet.Number}.pdf")))
            {
                PdfExporter.Export(pdf, template, sheet, scene);
            }

            const float scale = 4f;
            using var bitmap = new SKBitmap((int)(template.Format.WidthMm * scale), (int)(template.Format.HeightMm * scale));
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);
            var viewport = new Viewport(new Point2(template.Format.WidthMm / 2, template.Format.HeightMm / 2), scale, bitmap.Width, bitmap.Height);
            Renderer.DrawFrame(canvas, viewport, template, sheet);
            Renderer.DrawBase(canvas, viewport, scene);
            canvas.Flush();
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            using var png = File.Create(Path.Combine(outputDir, $"machine-24v-sheet{sheet.Number}.png"));
            data.SaveTo(png);
        }
    }

    /// <summary>SY-06: the sheet the owner approves the symbol set on, one cell per library symbol with its pins, names and id;
    /// <c>DCAD_SYMBOLS</c> (ids without the namespace, by comma) keeps those symbols only, in that order.</summary>
    [Fact]
    public void Export_SymbolSheet_To_Png()
    {
        var root = FindRepoRoot();
        var outputDir = OutputDir(root);

        const int Columns = 5;
        const double CellWidth = 50;
        var symbols = LibraryStore.Load([Path.Combine(root, "tests", "TestLibrary"), Path.Combine(root, "library")]).Symbols.ToList();
        if (Environment.GetEnvironmentVariable("DCAD_SYMBOLS") is { Length: > 0 } chosen)
        {
            symbols = [.. chosen.Split(',').Select(id => symbols.Single(s => s.Id.Id == id))];
        }

        Assert.NotEmpty(symbols);

        // Each row is as high as its tallest symbol, with room for a drawing past the pins and for the three lines of text.
        const double Above = 10;
        const double Below = 14;
        var tops = new List<double> { 0 }; // of each row, downwards; turned into page coordinates below
        foreach (var row in symbols.Chunk(Columns))
        {
            tops.Add(tops[^1] + Above + Below + row.Max(s => s.Pins.Max(p => p.Position.Y) - s.Pins.Min(p => p.Position.Y)));
        }

        var items = new List<RenderItem>();
        for (var i = 0; i < symbols.Count; i++)
        {
            var symbol = symbols[i];
            var (top, bottom) = (tops[^1] - tops[i / Columns], tops[^1] - tops[(i / Columns) + 1]);
            var origin = new Point2(20 + ((i % Columns) * CellWidth) - symbol.Pins.Average(p => p.Position.X), top - Above - symbol.Pins.Max(p => p.Position.Y));
            items.Add(new SymbolRefRenderItem
            {
                Owner = default,
                Bounds = new Rect2(origin.X - 10, origin.Y - 20, origin.X + 30, origin.Y + 10),
                Symbol = new SymbolDef
                {
                    Id = symbol.Id.Id,
                    Graphics = symbol.Graphics,
                    PinAnchors = ValueList.From(symbol.Pins.Select(p => new SymbolPinAnchor(new LocalPinRef("P", p.Id), p.Position, p.Outward))),
                },
                Position = origin,
                Rotation = Rotation.R0,
                Mirrored = false,
            });
            foreach (var pin in symbol.Pins)
            {
                var world = pin.Position + origin;
                var number = world + pin.Outward switch
                {
                    Direction.Left => new Point2(0.4, 0.5),
                    Direction.Right => new Point2(-2, 0.5),
                    Direction.Up => new Point2(0.5, -1.6),
                    _ => new Point2(0.5, 0.2),
                };
                items.Add(new TextRenderItem { Owner = default, Bounds = new Rect2(number.X, number.Y, number.X + 2, number.Y + 1.4), Position = number, Text = pin.Id, HeightMm = 1.4 });
                items.Add(new PinMarkerRenderItem { Owner = default, Bounds = new Rect2(world.X, world.Y, world.X, world.Y), Pin = new LocalPinRef("P", pin.Id), Position = world });
            }

            var label = new Point2(2 + ((i % Columns) * CellWidth), bottom + 1.5);
            foreach (var (text, up, size) in new[] { (symbol.Names["vi"], 4.4, 2.0), (symbol.Names["en"], 2.0, 1.6), (symbol.Id.Id, 0.0, 1.6) })
            {
                var at = label + new Point2(0, up);
                items.Add(new TextRenderItem { Owner = default, Bounds = new Rect2(at.X, at.Y, at.X + 46, at.Y + size), Position = at, Text = text, HeightMm = size });
            }

            items.Add(new RectRenderItem { Owner = default, Bounds = new Rect2(i % Columns * CellWidth, bottom, ((i % Columns) + 1) * CellWidth, top), Corner1 = new Point2(i % Columns * CellWidth, bottom), Corner2 = new Point2(((i % Columns) + 1) * CellWidth, top) });
        }

        const double Zoom = 5;
        var width = (int)(Columns * CellWidth * Zoom);
        var height = (int)(tops[^1] * Zoom);
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            Renderer.DrawBase(canvas, new Viewport(new Point2(Columns * CellWidth / 2, tops[^1] / 2), Zoom, width, height), new Scene(items));
        }

        var path = Path.Combine(outputDir, "symbol-sheet.png");
        using (var stream = File.Create(path))
        using (var data = bitmap.Encode(SKEncodedImageFormat.Png, 90))
        {
            data.SaveTo(stream);
        }

        Assert.True(new FileInfo(path).Length > 0);
    }

    /// <summary>WR-02: the sheet the owner reviews the routing on: all 16 direction pairs, at four relative positions each, and the same cases as text for routing.md.</summary>
    [Fact]
    public void Export_RoutingSheet_To_Png()
    {
        var root = FindRepoRoot();
        var outputDir = OutputDir(root);
        const double CellWidth = 70;
        const double CellHeight = 50;
        Direction[] directions = [Direction.Left, Direction.Right, Direction.Up, Direction.Down];
        Point2[] places = [new(25, 15), new(-25, 15), new(25, -15), new(-25, -15)];
        var items = new List<RenderItem>();
        var table = new System.Text.StringBuilder();
        var cell = 0;
        foreach (var leaving in directions)
        {
            foreach (var leavingTo in directions)
            {
                foreach (var place in places)
                {
                    var origin = new Point2(35 + ((cell % 8) * CellWidth), 175 - ((cell / 8) * CellHeight) + 0);
                    var a = new Point2(origin.X, origin.Y);
                    var b = a + place;
                    var path = Dcad.Canvas.Routing.WireRouter.Route(a, leaving, b, leavingTo);
                    items.Add(new WireRenderItem { Owner = default, Bounds = Rect2.FromCorners(a, b), Points = Dcad.Core.Collections.ValueList.From(path) });
                    foreach (var end in new[] { a, b })
                    {
                        items.Add(new PinMarkerRenderItem { Owner = default, Bounds = new Rect2(end.X, end.Y, end.X, end.Y), Pin = new LocalPinRef("P", "1"), Position = end });
                    }

                    var label = new Point2(origin.X - 30, origin.Y + 20);
                    items.Add(new TextRenderItem { Owner = default, Bounds = new Rect2(label.X, label.Y, label.X + 30, label.Y + 2), Position = label, Text = $"{leaving} / {leavingTo}", HeightMm = 2 });
                    table.Append(System.Globalization.CultureInfo.InvariantCulture, $"{leaving} {leavingTo} {place.X},{place.Y}: {path.Count - 2} bends:");
                    foreach (var point in path)
                    {
                        table.Append(System.Globalization.CultureInfo.InvariantCulture, $" ({point.X - a.X},{point.Y - a.Y})");
                    }

                    table.AppendLine();
                    cell++;
                }
            }
        }

        const double Zoom = 3;
        var rows = (cell + 7) / 8;
        var width = (int)(8 * CellWidth * Zoom);
        var height = (int)(rows * CellHeight * Zoom);
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            var center = new Point2(8 * CellWidth / 2, 200 - (rows * CellHeight / 2));
            Renderer.DrawBase(canvas, new Viewport(center, Zoom, width, height), new Scene(items));
        }

        using (var stream = File.Create(Path.Combine(outputDir, "routing-sheet.png")))
        using (var data = bitmap.Encode(SKEncodedImageFormat.Png, 90))
        {
            data.SaveTo(stream);
        }

        File.WriteAllText(Path.Combine(outputDir, "routing-cases.txt"), table.ToString());
        Assert.True(new FileInfo(Path.Combine(outputDir, "routing-sheet.png")).Length > 0);
    }
}

