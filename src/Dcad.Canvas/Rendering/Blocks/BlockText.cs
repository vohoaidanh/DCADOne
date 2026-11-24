// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>Draws a text into a box of a block: aligned, wrapped on its words and shrunk until it fits (CR-34).</summary>
internal static class BlockText
{
    private const float Shrink = 0.9f;

    /// <summary>
    /// Draws <paramref name="text"/> wrapped to <paramref name="box"/>'s width and centred on its height. When the lines are
    /// taller than the box the size shrinks by a tenth until they fit or <paramref name="minSize"/> is reached; what still
    /// does not fit is cut, the last line ending in an ellipsis.
    /// </summary>
    public static void DrawWrapped(SKCanvas canvas, string text, SKRect box, float size, float minSize, BlockTextAlign align, SKPaint paint)
    {
        if (string.IsNullOrEmpty(text) || box.Width < 2 || box.Height < 2)
        {
            return;
        }

        var current = Math.Max(size, minSize);
        while (true)
        {
            using var font = new SKFont(DrawingFonts.Regular, current);
            var lines = Wrap(text, font, box.Width);
            var lineHeight = font.Spacing;
            var fits = (int)Math.Floor(box.Height / lineHeight);
            if (lines.Count <= Math.Max(fits, 1) || current <= minSize)
            {
                var shown = Math.Max(fits, 1);
                if (lines.Count > shown)
                {
                    lines = [.. lines.Take(shown - 1), Ellipsis(string.Join(' ', lines.Skip(shown - 1)), font, box.Width)];
                }

                var top = box.Top + ((box.Height - (lines.Count * lineHeight)) / 2);
                for (var i = 0; i < lines.Count; i++)
                {
                    var x = X(box, font.MeasureText(lines[i]), align);
                    canvas.DrawText(lines[i], x, top + (i * lineHeight) - font.Metrics.Ascent, font, paint);
                }

                return;
            }

            current = Math.Max(minSize, current * Shrink);
        }
    }

    /// <summary>Draws one line, shrunk to fit the width of <paramref name="box"/> when it is wider.</summary>
    public static void DrawLine(SKCanvas canvas, string text, SKRect box, float baseline, SKFont font, BlockTextAlign align, SKPaint paint)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var width = font.MeasureText(text);
        if (width > box.Width && box.Width > 10f)
        {
            using var scaled = new SKFont(font.Typeface, font.Size * (box.Width / width));
            canvas.DrawText(text, X(box, scaled.MeasureText(text), align), baseline, scaled, paint);
        }
        else
        {
            canvas.DrawText(text, X(box, width, align), baseline, font, paint);
        }
    }

    private static float X(SKRect box, float width, BlockTextAlign align) => align switch
    {
        BlockTextAlign.Center => box.MidX - (width / 2),
        BlockTextAlign.Right => box.Right - width,
        _ => box.Left,
    };

    private static List<string> Wrap(string text, SKFont font, float maxWidth)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            var line = string.Empty;
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (font.MeasureText(candidate) <= maxWidth)
                {
                    line = candidate;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                }

                line = word;
                while (font.MeasureText(line) > maxWidth && line.Length > 1)
                {
                    var cut = Fit(line, font, maxWidth);
                    lines.Add(line[..cut]);
                    line = line[cut..];
                }
            }

            lines.Add(line);
        }

        return lines;
    }

    /// <summary>How many characters of <paramref name="text"/> fit in <paramref name="maxWidth"/> (at least one).</summary>
    private static int Fit(string text, SKFont font, float maxWidth)
    {
        var count = 1;
        while (count < text.Length && font.MeasureText(text[..(count + 1)]) <= maxWidth)
        {
            count++;
        }

        return count;
    }

    private static string Ellipsis(string text, SKFont font, float maxWidth)
    {
        const string Mark = "…";
        var cut = text;
        while (cut.Length > 0 && font.MeasureText(cut + Mark) > maxWidth)
        {
            cut = cut[..^1];
        }

        return cut + Mark;
    }
}
