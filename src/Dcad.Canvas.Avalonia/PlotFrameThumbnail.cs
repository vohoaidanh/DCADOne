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
/// CR-34: a plot frame drawn as a picture - the paper, the frame, the zones and every block, with the data of
/// <paramref name="document"/> (or of a sample project when it is null), exactly as the page editor and the PDF draw it. The
/// cards of the frame page and the preview of the frame form show it.
/// </summary>
public static class PlotFrameThumbnail
{
    private const int MaxWidthPixels = 2000;
    private const double MaxAspect = 3.0;

    /// <summary>A bitmap <paramref name="widthPixels"/> wide with the frame's proportions; the page's own values (number, description, title
    /// block fields) come from <paramref name="page"/> when given, else from a sample page.</summary>
    public static Bitmap Render(PlotFrame frame, ProjectDocument? document, int widthPixels, string? language = null, Sheet? page = null)
    {
        ArgumentNullException.ThrowIfNull(frame);
        // A half-typed or broken paper size must not ask for a huge picture: the height is at most MaxAspect times the width.
        var paperWidth = Math.Max(1.0, frame.Format.WidthMm);
        var paperHeight = Math.Max(1.0, frame.Format.HeightMm);
        var width = Math.Clamp(widthPixels, 16, MaxWidthPixels);
        var height = Math.Clamp((int)Math.Round(width * paperHeight / paperWidth), 16, (int)(width * MaxAspect));
        var scale = Math.Min(width / paperWidth, height / paperHeight);
        using var surface = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(surface))
        {
            canvas.Clear(SKColors.White);
            var shown = document ?? Sample();
            var sheet = page is null
                ? new Sheet { Id = SheetId.New(), Number = 1, Title = "Sample page", PlotFrameId = frame.Id }
                : page with { PlotFrameId = frame.Id };
            var viewport = new Viewport(new Point2(paperWidth / 2, paperHeight / 2), scale, width, height);
            Renderer.DrawFrame(canvas, viewport, frame, sheet, RenderOptions.Default with { Captions = TitleBlockCaptions.For(language) }, shown);
        }

        using var image = SKImage.FromBitmap(surface);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(data.ToArray());
        return new Bitmap(stream);
    }

    /// <summary>A small project to fill a title block and a revision table with, when the frame is shown with no project.</summary>
    public static ProjectDocument Sample() => ProjectDocument.Create("Sample project", new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero)) with
    {
        Revisions =
        [
            new Revision("A", new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero), "Author", "First issue"),
            new Revision("B", new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.Zero), "Author", "Fuse F3 moved to 15 A"),
        ],
    };
}
