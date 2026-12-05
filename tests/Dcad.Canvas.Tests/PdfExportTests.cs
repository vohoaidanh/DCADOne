// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using SkiaSharp;
using UglyToad.PdfPig;

namespace Dcad.Canvas.Tests;

/// <summary>RP-01: the pages of a project in one PDF - read back for pages, sizes, order and text.</summary>
public sealed class PdfExportTests
{
    private const double PointsPerMm = 72.0 / 25.4;

    private static (ProjectDocument Document, IPartCatalog Catalog) Sample(string name)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "dcad.slnx")))
        {
            root = root.Parent;
        }

        var library = LibraryStore.Load([Path.Combine(root!.FullName, "tests", "TestLibrary"), Path.Combine(root!.FullName, "library")]);
        return (ProjectStorage.Load(Path.Combine(root.FullName, "samples", name + ".dcad")).Document, new InMemoryPartCatalog(library.Parts, library.Symbols));
    }

    private static byte[] Export(ProjectDocument document, IPartCatalog catalog, IReadOnlyList<SheetId> sheets, bool blackAndWhite = false, string? language = null)
    {
        using var stream = new MemoryStream();
        PdfExporter.Export(stream, document, sheets, new PdfOptions { Catalog = catalog, BlackAndWhite = blackAndWhite, Language = language }, TestContext.Current.CancellationToken);
        return stream.ToArray();
    }

    [Fact]
    public void EveryPage_OneSheetEach_AtItsPaperSize_InPageNumberOrder_TitleBlockInThePrintLanguage()
    {
        var (document, catalog) = Sample("machine-24v");
        var sheets = PageRanges.All(document);
        var progress = new List<(int, int)>();
        using var stream = new MemoryStream();
        PdfExporter.Export(stream, document, sheets, new PdfOptions { Catalog = catalog, Progress = new SyncProgress(progress.Add) }, TestContext.Current.CancellationToken);

        using var pdf = PdfDocument.Open(stream.ToArray());
        Assert.Equal(document.Sheets.Count, pdf.NumberOfPages);
        Assert.Equal(Enumerable.Range(1, sheets.Count).Select(i => (i, sheets.Count)), progress);
        var ordered = document.Sheets.Values.OrderBy(s => s.Number).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var page = pdf.GetPage(i + 1);
            var template = PdfExporter.PlotFrameOf(document, ordered[i]);
            Assert.Equal(template.Format.WidthMm * PointsPerMm, page.Width, 1);
            Assert.Equal(template.Format.HeightMm * PointsPerMm, page.Height, 1);
            Assert.Contains($"Page {ordered[i].Number} / {document.Sheets.Count}", Words(page)); // the project's print language (English unless set)
        }
    }

    [Fact]
    public void ThePagesOfARange_Only_AndTheLanguageChosen()
    {
        var (document, catalog) = Sample("machine-24v");
        var range = PageRanges.Parse("2-3", document);
        Assert.True(range.IsValid);

        using var pdf = PdfDocument.Open(Export(document, catalog, range.Sheets, language: "vi"));
        Assert.Equal(2, pdf.NumberOfPages);
        Assert.Contains($"Trang 2 / {document.Sheets.Count}", Words(pdf.GetPage(1)));
        Assert.Contains($"Trang 3 / {document.Sheets.Count}", Words(pdf.GetPage(2)));
    }

    [Fact]
    public void VietnameseText_IsText_InThePdf()
    {
        var (document, catalog) = Sample("headlamp");
        var first = document.Sheets.Values.OrderBy(s => s.Number).First();
        document = document with { Sheets = document.Sheets.SetItem(first.Id, first with { Title = "Đèn pha trái" }) };

        using var pdf = PdfDocument.Open(Export(document, catalog, [first.Id]));
        Assert.Contains("Đèn pha trái", Words(pdf.GetPage(1)));
    }

    [Fact]
    public void PageRanges_ByNumber_SortedOnce_AndSayWhatIsWrong()
    {
        var (document, _) = Sample("machine-24v"); // pages 1…4
        var numbers = document.Sheets.ToDictionary(s => s.Key, s => s.Value.Number);

        Assert.Equal([1, 2, 3, 4], PageRanges.Parse("4, 1-3, 2", document).Sheets.Select(id => numbers[id]));
        Assert.Equal([1, 3], PageRanges.Parse(" 3 ,1 ", document).Sheets.Select(id => numbers[id]));
        Assert.Equal(9, PageRanges.Parse("1, 9", document).MissingPage);
        Assert.Equal("x", PageRanges.Parse("1, x", document).BadPart);
        Assert.Equal("3-1", PageRanges.Parse("3-1", document).BadPart);
        Assert.False(PageRanges.Parse("", document).IsValid);
    }

    [Fact]
    public void BlackAndWhite_HasNoColour()
    {
        var (document, catalog) = Sample("machine-24v");
        var sheet = document.Sheets.Values.OrderBy(s => s.Number).First();
        Assert.True(ColouredPixels(document, catalog, sheet, PdfExporter.PrintOptions(blackAndWhite: false)) > 0); // wires are blue on paper
        Assert.Equal(0, ColouredPixels(document, catalog, sheet, PdfExporter.PrintOptions(blackAndWhite: true)));
    }

    [Fact]
    public void ALockedFile_IsReported_AndLeftAsItWas_WithNothingPartial()
    {
        var (document, catalog) = Sample("headlamp");
        var folder = Directory.CreateTempSubdirectory("dcad-pdf-");
        try
        {
            var target = Path.Combine(folder.FullName, "out.pdf");
            File.WriteAllText(target, "before");
            using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var error = Assert.ThrowsAny<Exception>(() => PdfExporter.ExportToFile(target, document, PageRanges.All(document), new PdfOptions { Catalog = catalog }, TestContext.Current.CancellationToken));
                Assert.True(error is IOException or UnauthorizedAccessException, error.GetType().Name); // what the file system says
            }

            Assert.Equal("before", File.ReadAllText(target));
            Assert.Equal([target], Directory.GetFiles(folder.FullName));

            PdfExporter.ExportToFile(target, document, PageRanges.All(document), new PdfOptions { Catalog = catalog }, TestContext.Current.CancellationToken);
            using var pdf = PdfDocument.Open(target);
            Assert.Equal(document.Sheets.Count, pdf.NumberOfPages);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void FiftyA3Pages_StayWithinTheBudget()
    {
        var (document, catalog) = Sample("machine-24v");
        var pages = Enumerable.Repeat(PageRanges.All(document), 13).SelectMany(p => p).ToList(); // 52 A3 pages
        using var stream = new MemoryStream();
        var time = System.Diagnostics.Stopwatch.StartNew();
        PdfExporter.Export(stream, document, pages, new PdfOptions { Catalog = catalog }, TestContext.Current.CancellationToken);
        time.Stop();

        // RP-01: under 5 s in Release and under 5 MB without images; a Debug test run gets twice the time.
        Assert.True(time.Elapsed.TotalSeconds < 10, $"52 pages took {time.Elapsed.TotalSeconds:F1} s.");
        Assert.True(stream.Length < 5 * 1024 * 1024, $"52 pages are {stream.Length / 1024} KB.");
    }

    // The words of a page joined by spaces: PdfPig's letters carry no spaces between words placed apart.
    private static string Words(UglyToad.PdfPig.Content.Page page) => string.Join(' ', page.GetWords().Select(w => w.Text));

    private static int ColouredPixels(ProjectDocument document, IPartCatalog catalog, Sheet sheet, RenderOptions options)
    {
        var template = PdfExporter.PlotFrameOf(document, sheet);
        const float scale = 2f;
        using var bitmap = new SKBitmap((int)(template.Format.WidthMm * scale), (int)(template.Format.HeightMm * scale));
        using var canvas = new SKCanvas(bitmap);
        var viewport = new Viewport(new Point2(template.Format.WidthMm / 2, template.Format.HeightMm / 2), scale, bitmap.Width, bitmap.Height);
        Renderer.DrawFrame(canvas, viewport, template, sheet, options, document);
        Renderer.DrawBase(canvas, viewport, SceneBuilder.Build(sheet, document, catalog), options);
        canvas.Flush();
        var coloured = 0;
        foreach (var pixel in bitmap.Pixels)
        {
            if (Math.Max(Math.Abs(pixel.Red - pixel.Green), Math.Max(Math.Abs(pixel.Green - pixel.Blue), Math.Abs(pixel.Red - pixel.Blue))) > 24)
            {
                coloured++;
            }
        }

        return coloured;
    }

    private sealed class SyncProgress(Action<(int, int)> report) : IProgress<(int Page, int Count)>
    {
        public void Report((int Page, int Count) value) => report(value);
    }
}
