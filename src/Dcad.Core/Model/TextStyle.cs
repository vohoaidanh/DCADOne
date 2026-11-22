// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

namespace Dcad.Core.Model;

/// <summary>
/// CR-21: how a text looks - its height, font, colour, weight and slant. Every member may be left out (null) to take it from
/// the level above: a placed symbol's text over its part's (<see cref="Library.Part.TextStyles"/>), over the project's for
/// its kind (<see cref="DrawingSettings.TextStyles"/>), over the drawing's built-in look. Where a text sits and which way it
/// reads is its placement (<see cref="SymbolText.At"/>, <see cref="SymbolText.Rotation"/>), not its style.
/// </summary>
public sealed record TextStyle
{
    public const double MinHeightMm = 0.5;
    public const double MaxHeightMm = 50;

    /// <summary>The text heights offered in lists (the same as a free text's, SR-TXT-02); any height in range may be typed.</summary>
    public static IReadOnlyList<double> Heights { get; } = [1.8, 2.5, 3.5, 5, 7];

    public static TextStyle Empty { get; } = new();

    /// <summary>Millimetres on paper, <see cref="MinHeightMm"/> … <see cref="MaxHeightMm"/>.</summary>
    public double? HeightMm { get; init; }

    /// <summary>One of <see cref="TextFonts.All"/>; a name this build does not have is kept and drawn in the default font.</summary>
    public string? Font { get; init; }

    /// <summary>0xRRGGBB, drawn as it is on screen and on paper; null = the drawing's text colour (it follows the theme).</summary>
    public uint? Color { get; init; }

    public bool? Bold { get; init; }

    public bool? Italic { get; init; }

    /// <summary>CR-22: a frame drawn around the text.</summary>
    public bool? Frame { get; init; }

    /// <summary>CR-22: the paper shows behind the text - a wire or a line under it is hidden there.</summary>
    public bool? Mask { get; init; }

    public bool IsEmpty => HeightMm is null && Font is null && Color is null && Bold is null && Italic is null && Frame is null && Mask is null;

    /// <summary>Whether its height, when it has one, is in range.</summary>
    public bool IsValid => HeightMm is not { } height || (height >= MinHeightMm && height <= MaxHeightMm);

    /// <summary>This style, with what it leaves out taken from <paramref name="under"/>.</summary>
    public TextStyle Over(TextStyle? under) => under is null ? this : new TextStyle
    {
        HeightMm = HeightMm ?? under.HeightMm,
        Font = Font ?? under.Font,
        Color = Color ?? under.Color,
        Bold = Bold ?? under.Bold,
        Italic = Italic ?? under.Italic,
        Frame = Frame ?? under.Frame,
        Mask = Mask ?? under.Mask,
    };

    /// <summary>"#RRGGBB", as files write a colour.</summary>
    public static string ColorText(uint rgb) => "#" + (rgb & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);

    /// <summary>A colour read from "#RRGGBB"; false for anything else.</summary>
    public static bool TryParseColor(string? text, out uint rgb)
    {
        rgb = 0;
        return text is { Length: 7 } && text[0] == '#'
            && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb);
    }
}

/// <summary>CR-21, CR-22: the fonts a drawing can use - built into the app (all SIL OFL 1.1, with Vietnamese), so a page and
/// its PDF look the same on every machine. The first is the default.</summary>
public static class TextFonts
{
    public const string Inter = "Inter";

    /// <summary>CR-22: narrow, for crowded pages.</summary>
    public const string RobotoCondensed = "Roboto Condensed";

    /// <summary>CR-22: every character as wide as the next - the technical look (signal names, codes).</summary>
    public const string JetBrainsMono = "JetBrains Mono";

    public static IReadOnlyList<string> All { get; } = [Inter, RobotoCondensed, JetBrainsMono];
}

/// <summary>CR-21: the few colours a text is given from a palette (black, red, blue, green, brown, orange, grey, violet).</summary>
public static class TextColors
{
    public static IReadOnlyList<(string Code, uint Rgb)> Palette { get; } =
    [
        ("BK", 0x000000), ("RD", 0xC00000), ("BU", 0x0050C0), ("GN", 0x008000),
        ("BN", 0x8B4513), ("OG", 0xE07000), ("GY", 0x808080), ("VT", 0x7030A0),
    ];
}
