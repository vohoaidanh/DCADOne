// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// CR-35: the reference grid of a page - its columns and rows, whose cells are the zones (<c>C4</c>) a cross-reference names. The
/// strip between the outer and the inner border carries the labels.
/// </summary>
public sealed record ReferenceGrid
{
    public required int Columns { get; init; }

    public required int Rows { get; init; }

    /// <summary>Width of the label strip in mm between the outer and the inner border.</summary>
    public double StripWidthMm { get; init; } = 5.0;
}

/// <summary>
/// CR-35: the page format - the paper, the margins and the reference grid (ISO 5457). Numbers only; nothing is drawn by hand.
/// The drawing area is what lies inside the margins and the label strip.
/// </summary>
public sealed record PageFormat
{
    public required string Paper { get; init; }

    public PaperOrientation Orientation { get; init; }

    public required double WidthMm { get; init; }

    public required double HeightMm { get; init; }

    /// <summary>Margin on the binding edge (left) in mm for punching/filing (IEC 61082-1 / ISO 5457).</summary>
    public double MarginLeftMm { get; init; } = 20.0;

    public double MarginTopMm { get; init; } = 5.0;

    public double MarginRightMm { get; init; } = 5.0;

    public double MarginBottomMm { get; init; } = 5.0;

    public required ReferenceGrid Grid { get; init; }

    public double DrawingLeftMm => MarginLeftMm + Grid.StripWidthMm;

    public double DrawingBottomMm => MarginBottomMm + Grid.StripWidthMm;

    public double DrawingRightMm => WidthMm - MarginRightMm - Grid.StripWidthMm;

    public double DrawingTopMm => HeightMm - MarginTopMm - Grid.StripWidthMm;

    public double DrawingWidthMm => DrawingRightMm - DrawingLeftMm;

    public double DrawingHeightMm => DrawingTopMm - DrawingBottomMm;
}
