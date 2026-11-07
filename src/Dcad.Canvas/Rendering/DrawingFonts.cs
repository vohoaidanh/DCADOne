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
    private static readonly Lazy<SKTypeface> LoadedBold = new(() => SKTypeface.FromFamilyName(Regular.FamilyName, SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? Regular);
    private static readonly Lazy<SKTypeface> LoadedItalic = new(() => SKTypeface.FromFamilyName(Regular.FamilyName, SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Italic) ?? Regular);
    private static readonly Lazy<SKTypeface> LoadedBoldItalic = new(() => SKTypeface.FromFamilyName(Regular.FamilyName, SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Italic) ?? Regular);

    public static SKTypeface Regular => Loaded.Value;

    public static SKTypeface Bold => LoadedBold.Value;

    public static SKTypeface Italic => LoadedItalic.Value;

    public static SKTypeface BoldItalic => LoadedBoldItalic.Value;

    public static SKTypeface For(bool bold, bool italic) => (bold, italic) switch
    {
        (true, true) => BoldItalic,
        (true, false) => Bold,
        (false, true) => Italic,
        _ => Regular,
    };

    private static SKTypeface Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Dcad.Canvas.Fonts.Inter-Regular.ttf");
        return (stream is null ? null : SKTypeface.FromStream(stream)) ?? SKTypeface.Default;
    }
}
