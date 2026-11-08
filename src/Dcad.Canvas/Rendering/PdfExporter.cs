// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>Exports one sheet to a single-page PDF via <see cref="SKDocument"/>. Same <see cref="Renderer"/> code as screen/PNG. See docs/03-architecture.md section 4.</summary>
public static class PdfExporter
{
    private const double PointsPerMm = 72.0 / 25.4;

    public static void Export(Stream destination, SheetTemplate template, Sheet sheet, Scene scene, RenderOptions? options = null, ProjectDocument? document = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(scene);

        var widthPt = (float)(template.WidthMm * PointsPerMm);
        var heightPt = (float)(template.HeightMm * PointsPerMm);

        using var pdfDocument = SKDocument.CreatePdf(destination);
        using var canvas = pdfDocument.BeginPage(widthPt, heightPt);

        var viewport = new Viewport(new Point2(template.WidthMm / 2, template.HeightMm / 2), PointsPerMm, widthPt, heightPt);

        // Paper: always light (VS-08), true widths (VS-03), no level of detail (VS-10 is for the screen).
        var print = (options ?? RenderOptions.Print) with
        {
            Style = DrawingStyle.Light,
            MinStrokePixels = RenderOptions.Print.MinStrokePixels,
            MinTextPixelHeight = RenderOptions.Print.MinTextPixelHeight,
            MinSymbolDetailPixelHeight = RenderOptions.Print.MinSymbolDetailPixelHeight,
            MinPinMarkerZoom = RenderOptions.Print.MinPinMarkerZoom,
            PinMarkerRadius = RenderOptions.Print.PinMarkerRadius,
            ShowFreePinMarkers = RenderOptions.Print.ShowFreePinMarkers,
        };
        Renderer.DrawFrame(canvas, viewport, template, sheet, print, document);
        Renderer.DrawBase(canvas, viewport, scene, print);

        pdfDocument.EndPage();
        pdfDocument.Close();
    }
}
