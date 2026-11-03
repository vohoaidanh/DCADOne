// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas;
using Dcad.Canvas.Rendering;
using Dcad.Core;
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

    [Fact]
    public void Export_HeadlampSample_To_Png_And_Pdf()
    {
        var root = FindRepoRoot();
        var samplePath = Path.Combine(root, "samples", "headlamp.dcad");
        var libraryPath = Path.Combine(root, "library");
        // DCAD_EXPORT_SAMPLES=1 keeps the files in samples/output (git-ignored) for a visual check;
        // otherwise a test run never writes into the repository.
        var outputDir = Environment.GetEnvironmentVariable("DCAD_EXPORT_SAMPLES") == "1"
            ? Path.Combine(root, "samples", "output")
            : Path.Combine(Path.GetTempPath(), "dcad-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDir);

        var libraryStore = LibraryStore.Load([libraryPath]);
        var catalog = new InMemoryPartCatalog(libraryStore.Parts, libraryStore.Symbols);
        var loaded = ProjectStorage.Load(samplePath);
        var doc = loaded.Document;

        Assert.NotEmpty(doc.Sheets);

        foreach (var sheet in doc.Sheets.Values.OrderBy(s => s.Number))
        {
            var template = SheetTemplateDefaults.All.TryGetValue(sheet.TemplateId, out var t)
                ? t
                : SheetTemplateDefaults.All[SheetTemplateDefaults.A3LandscapeId];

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
            var widthPx = (int)(template.WidthMm * scale);
            var heightPx = (int)(template.HeightMm * scale);

            using var bitmap = new SKBitmap(widthPx, heightPx);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);

            var viewport = new Viewport(
                new Point2(template.WidthMm / 2, template.HeightMm / 2),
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
}

