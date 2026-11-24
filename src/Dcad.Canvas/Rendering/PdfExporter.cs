// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>What an export of pages does beside drawing them (RP-01).</summary>
public sealed record PdfOptions
{
    /// <summary>The parts and symbols the pages draw (the project's own come first, as on screen).</summary>
    public required IPartCatalog Catalog { get; init; }

    /// <summary>*Black and white*: every line and text black, fills grey (<see cref="DrawingStyle.Monochrome"/>).</summary>
    public bool BlackAndWhite { get; init; }

    /// <summary>The title block's language ("vi", "en"); null = the project's print language.</summary>
    public string? Language { get; init; }

    /// <summary>More items of a page (a plugin's, IRenderItemProvider), drawn with the page's own.</summary>
    public Func<Sheet, IEnumerable<RenderItem>>? ExtraItems { get; init; }

    /// <summary>Told before each page: its position (1-based) and the page count.</summary>
    public IProgress<(int Page, int Count)>? Progress { get; init; }
}

/// <summary>
/// Pages to a PDF via <see cref="SKDocument"/> (RP-01): one page per sheet in the order given, each at its template's paper
/// size, vector, text as text in the embedded font, drawn by the same <see cref="Renderer"/> as the screen with
/// <see cref="RenderOptions.Print"/> - light style, no grid, no free-pin markers, no selection. Works on an immutable
/// snapshot, so it can run off the UI thread. See docs/03-architecture.md section 4.
/// </summary>
public static class PdfExporter
{
    private const double PointsPerMm = 72.0 / 25.4;

    /// <summary>The pages <paramref name="sheets"/> of <paramref name="document"/> into one PDF. A sheet the document
    /// lacks is skipped; <paramref name="cancellation"/> is checked before each page.</summary>
    public static void Export(Stream destination, ProjectDocument document, IReadOnlyList<SheetId> sheets, PdfOptions options, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(options);

        var pages = sheets.Where(document.Sheets.ContainsKey).Select(id => document.Sheets[id]).ToList();
        var crossReferences = CrossReferenceBuilder.Build(document, options.Catalog);
        var print = PrintOptions(options.BlackAndWhite) with { Captions = TitleBlockCaptions.For(options.Language ?? document.Settings.Print.Language) };
        using var pdf = SKDocument.CreatePdf(destination, new SKDocumentPdfMetadata
        {
            Title = document.Meta.Name,
            Author = document.Meta.Author ?? string.Empty,
            Creator = "DCAD One",
            Producer = "DCAD One",
            RasterDpi = 300,
        });
        for (var i = 0; i < pages.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            options.Progress?.Report((i + 1, pages.Count));
            var sheet = pages[i];
            var scene = SceneBuilder.Build(sheet, document, options.Catalog, extraItems: options.ExtraItems?.Invoke(sheet), crossReferences: crossReferences);
            WritePage(pdf, TemplateOf(document, sheet), sheet, scene, print, document);
        }

        pdf.Close();
    }

    /// <summary>
    /// The pages to the file <paramref name="path"/>, written next to it under a temporary name and then put in its
    /// place, so a failed or cancelled export leaves nothing partial and an existing file as it was. Throws what the
    /// file system says (IOException, UnauthorizedAccessException) or OperationCanceledException.
    /// </summary>
    public static void ExportToFile(string path, ProjectDocument document, IReadOnlyList<SheetId> sheets, PdfOptions options, CancellationToken cancellation = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var full = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, "." + Path.GetFileName(full) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Export(stream, document, sheets, options, cancellation);
            }

            File.Move(temporary, full, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>One sheet, its scene already built, to a single-page PDF (the screen's own scene, a test's).</summary>
    public static void Export(Stream destination, SheetTemplate template, Sheet sheet, Scene scene, RenderOptions? options = null, ProjectDocument? document = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(scene);

        // Paper: always light (VS-08), true widths (VS-03), no level of detail (VS-10 is for the screen).
        var print = (options ?? RenderOptions.Print) with
        {
            Style = options?.Monochrome == true ? DrawingStyle.Monochrome : DrawingStyle.Light,
            MinStrokePixels = RenderOptions.Print.MinStrokePixels,
            MinTextPixelHeight = RenderOptions.Print.MinTextPixelHeight,
            MinSymbolDetailPixelHeight = RenderOptions.Print.MinSymbolDetailPixelHeight,
            MinPinMarkerZoom = RenderOptions.Print.MinPinMarkerZoom,
            PinMarkerRadius = RenderOptions.Print.PinMarkerRadius,
            ShowFreePinMarkers = RenderOptions.Print.ShowFreePinMarkers,
            GridStepMm = null,
        };
        using var pdf = SKDocument.CreatePdf(destination);
        WritePage(pdf, template, sheet, scene, print, document);
        pdf.Close();
    }

    /// <summary>The template a sheet is drawn on: the project's, then the shipped one, then A3 landscape.</summary>
    public static SheetTemplate TemplateOf(ProjectDocument document, Sheet sheet)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sheet);
        return document.SheetTemplates.TryGetValue(sheet.TemplateId, out var template) || SheetTemplateDefaults.Shipped.TryGetValue(sheet.TemplateId, out template)
            ? template
            : SheetTemplateDefaults.All[SheetTemplateDefaults.A3LandscapeId];
    }

    /// <summary>The options a page is printed with (RP-01): <see cref="RenderOptions.Print"/> in the light style, or black and white.</summary>
    public static RenderOptions PrintOptions(bool blackAndWhite) =>
        RenderOptions.Print with { Style = blackAndWhite ? DrawingStyle.Monochrome : DrawingStyle.Light, Monochrome = blackAndWhite };

    private static void WritePage(SKDocument pdf, SheetTemplate template, Sheet sheet, Scene scene, RenderOptions print, ProjectDocument? document)
    {
        var widthPt = (float)(template.WidthMm * PointsPerMm);
        var heightPt = (float)(template.HeightMm * PointsPerMm);
        var canvas = pdf.BeginPage(widthPt, heightPt);
        var viewport = new Viewport(new Point2(template.WidthMm / 2, template.HeightMm / 2), PointsPerMm, widthPt, heightPt);
        Renderer.DrawFrame(canvas, viewport, template, sheet, print, document);
        Renderer.DrawBase(canvas, viewport, scene, print);
        pdf.EndPage();
    }
}
