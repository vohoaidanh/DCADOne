// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>The drawings' font (docs/ui VS-02): Inter, open-licensed with full Vietnamese coverage, embedded in this assembly
/// and so in every PDF, whatever fonts the machine has.</summary>
public static class DrawingFonts
{
    private static readonly Lazy<SKTypeface> Loaded = new(Load);

    /// <summary>The one face every drawing text uses (CR-21): bold and italic are made from it by the renderer
    /// (<see cref="SKFont.Embolden"/>, <see cref="SKFont.SkewX"/>), never taken from the system, so a page and its PDF are
    /// the same on every machine whatever fonts it has installed.</summary>
    public static SKTypeface Regular => Loaded.Value;

    private static SKTypeface Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Dcad.Canvas.Fonts.Inter-Regular.ttf");
        return (stream is null ? null : SKTypeface.FromStream(stream)) ?? SKTypeface.Default;
    }
}
