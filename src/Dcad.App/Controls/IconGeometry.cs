// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Controls;

/// <summary>
/// CR-27 (D-112): what a layer of an icon is painted with - a role, never a colour. <see cref="Ink"/> is the text
/// colour around the icon; the others are the theme's icon brushes (<c>ShIcon&lt;Role&gt;Brush</c> in ShellTheme.axaml),
/// so dcad's icons follow light and dark and are recoloured in one place.
/// </summary>
public enum IconRole
{
    Ink,
    Paper,
    White,
    Blue,
    Green,
    Orange,
    Red,
    Yellow,
    Purple,
    Teal,
}

/// <summary>One layer of an icon: SVG path data, filled and / or stroked by a role (D-112).</summary>
public sealed record IconLayer(
    string PathData,
    IconRole? Fill,
    IconRole? Stroke = null,
    double Width = 0,
    double Opacity = 1,
    IReadOnlyList<double>? Dash = null,
    bool RoundCap = false,
    bool RoundJoin = false);

/// <summary>One icon: its layers, bottom first, and the square they are drawn in (the SVG viewBox: left, top, size).</summary>
public sealed record IconGeometry(IReadOnlyList<IconLayer> Layers, double MinX, double MinY, double Size)
{
    /// <summary>A one-colour icon (Material Symbols, for the shell's chrome): one path filled with ink.</summary>
    public IconGeometry(string pathData, double minX, double minY, double size)
        : this([new IconLayer(pathData, IconRole.Ink)], minX, minY, size)
    {
    }
}
