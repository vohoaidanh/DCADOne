// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Frames;

/// <summary>CR-46: how high the letters of a field are printed, once its text is shrunk to the width its cell gives it.</summary>
public static class FrameTextFit
{
    /// <summary>The smallest letters of ISO 3098: below it a print cannot be read.</summary>
    public const double SmallestMm = 1.8;

    private const float MeasuredAt = 100f;

    /// <summary>
    /// The height in mm the value of <paramref name="field"/> is printed with where <paramref name="frame"/> has to shrink it below
    /// <see cref="SmallestMm"/> (the smallest of its places); null when it can be read. Letters drawn small on purpose are no matter.
    /// </summary>
    public static double? TooSmall(PlotFrame frame, ProjectDocument document, Sheet sheet, FrameField field)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(field);
        FrameContent? content = null;
        SKFont? font = null;
        double? smallest = null;
        try
        {
            foreach (var text in frame.TitleBlocks.SelectMany(p => p.Block.Elements).Concat(frame.Elements).OfType<TextElement>()
                .Where(t => t.MaxWidthMm > 0 && t.HeightMm >= SmallestMm && FrameFields.Prints(t.Text, field)))
            {
                content ??= new FrameContent(document, sheet, TitleBlockCaptions.For(document.Settings.Print.Language));
                font ??= new SKFont(DrawingFonts.Regular, MeasuredAt);
                var width = font.MeasureText(content.Evaluate(text.Text)) / MeasuredAt * text.HeightMm;
                var height = width > text.MaxWidthMm ? text.HeightMm * text.MaxWidthMm / width : text.HeightMm;
                if (height < SmallestMm && (smallest is null || height < smallest))
                {
                    smallest = height;
                }
            }
        }
        finally
        {
            font?.Dispose();
        }

        return smallest;
    }
}
