// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Media.Imaging;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// CR-34: a page template drawn as a picture - the paper, the frame, the zones and every block, with the data of
/// <paramref name="document"/> (or of a sample project when it is null), exactly as the page editor and the PDF draw it. The
/// cards of the template page and the preview of the template form show it.
/// </summary>
public static class TemplateThumbnail
{
    /// <summary>A bitmap <paramref name="widthPixels"/> wide with the template's proportions.</summary>
    public static Bitmap Render(SheetTemplate template, ProjectDocument? document, int widthPixels, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        var width = Math.Max(16, widthPixels);
        var height = Math.Max(16, (int)Math.Round(width * template.HeightMm / Math.Max(1.0, template.WidthMm)));
        using var surface = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(surface))
        {
            canvas.Clear(SKColors.White);
            var shown = document ?? Sample();
            var sheet = new Sheet { Id = SheetId.New(), Number = 1, Title = "Sample page", TemplateId = template.Id };
            var viewport = new Viewport(new Point2(template.WidthMm / 2, template.HeightMm / 2), width / template.WidthMm, width, height);
            Renderer.DrawFrame(canvas, viewport, template, sheet, RenderOptions.Default with { Captions = TitleBlockCaptions.For(language) }, shown);
        }

        using var image = SKImage.FromBitmap(surface);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(data.ToArray());
        return new Bitmap(stream);
    }

    /// <summary>A small project to fill a title block and a revision table with, when the template is shown with no project.</summary>
    public static ProjectDocument Sample() => ProjectDocument.Create("Sample project", new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero)) with
    {
        Revisions =
        [
            new Revision("A", new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero), "Author", "First issue"),
            new Revision("B", new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.Zero), "Author", "Fuse F3 moved to 15 A"),
        ],
    };
}
