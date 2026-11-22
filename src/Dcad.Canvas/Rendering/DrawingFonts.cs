// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>The drawings' fonts (docs/ui VS-02, CR-22): the built-in <see cref="TextFonts"/>, open-licensed with full Vietnamese
/// coverage, embedded in this assembly and so in every PDF, whatever fonts the machine has.</summary>
public static class DrawingFonts
{
    private static readonly Lazy<SKTypeface> Inter = new(() => Load("Inter-Regular.ttf", SKTypeface.Default));
    private static readonly Lazy<SKTypeface> Condensed = new(() => Load("RobotoCondensed-VF.ttf", Inter.Value));
    private static readonly Lazy<SKTypeface> Mono = new(() => Load("JetBrainsMono-Regular.ttf", Inter.Value));

    /// <summary>The default face (Inter). Bold and italic are made from a face by the renderer (<see cref="SKFont.Embolden"/>,
    /// <see cref="SKFont.SkewX"/>), never taken from the system, so a page and its PDF are the same on every machine.</summary>
    public static SKTypeface Regular => Inter.Value;

    /// <summary>The face of a font named by a text style; the default for none or for a name this build does not have.</summary>
    public static SKTypeface For(string? font) => font switch
    {
        TextFonts.RobotoCondensed => Condensed.Value,
        TextFonts.JetBrainsMono => Mono.Value,
        _ => Inter.Value,
    };

    /// <summary>How wide a character is on average, as a part of the text's height - what the layout reserves for a text before it
    /// is drawn (generous for Inter, which the layout was tuned with; the others in proportion to their measured widths).</summary>
    public static double WidthFactor(string? font) => font switch
    {
        TextFonts.RobotoCondensed => 0.5,
        TextFonts.JetBrainsMono => 0.68,
        _ => 0.6,
    };

    private static SKTypeface Load(string file, SKTypeface fallback)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Dcad.Canvas.Fonts." + file);
        return (stream is null ? null : SKTypeface.FromStream(stream)) ?? fallback;
    }
}
