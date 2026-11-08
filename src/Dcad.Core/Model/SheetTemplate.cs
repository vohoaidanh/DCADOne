// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Paper size, zone grid and title block fields of a sheet (ISO 5457 / ISO 7200 defaults).</summary>
public sealed record SheetTemplate
{
    public required string Id { get; init; }

    public required string Paper { get; init; }

    public PaperOrientation Orientation { get; init; }

    public required double WidthMm { get; init; }

    public required double HeightMm { get; init; }

    public required int ZoneColumns { get; init; }

    public required int ZoneRows { get; init; }

    public ValueList<string> TitleBlockFields { get; init; } = [];

    /// <summary>Margin on the binding edge (left) in mm for punching/filing (IEC 61082-1 / ISO 5457).</summary>
    public double MarginLeftMm { get; init; } = 20.0;

    /// <summary>Top margin in mm.</summary>
    public double MarginTopMm { get; init; } = 5.0;

    /// <summary>Right margin in mm.</summary>
    public double MarginRightMm { get; init; } = 5.0;

    /// <summary>Bottom margin in mm.</summary>
    public double MarginBottomMm { get; init; } = 5.0;

    /// <summary>Width of the zone coordinate header strip in mm between outer and inner borders.</summary>
    public double ZoneStripWidthMm { get; init; } = 5.0;

    /// <summary>Width of the title block in mm (ISO 7200 default: 180 mm).</summary>
    public double TitleBlockWidthMm { get; init; } = 180.0;

    /// <summary>Height of the title block in mm (ISO 7200 default: 40 mm).</summary>
    public double TitleBlockHeightMm { get; init; } = 40.0;

    /// <summary>Whether this template renders an ISO 7200 title block.</summary>
    public bool HasTitleBlock { get; init; } = true;

    /// <summary>Left X coordinate of the active drawing area.</summary>
    public double DrawingLeftMm => MarginLeftMm + ZoneStripWidthMm;

    /// <summary>Bottom Y coordinate of the active drawing area.</summary>
    public double DrawingBottomMm => MarginBottomMm + ZoneStripWidthMm;

    /// <summary>Right X coordinate of the active drawing area.</summary>
    public double DrawingRightMm => WidthMm - MarginRightMm - ZoneStripWidthMm;

    /// <summary>Top Y coordinate of the active drawing area.</summary>
    public double DrawingTopMm => HeightMm - MarginTopMm - ZoneStripWidthMm;

    /// <summary>Width of the active drawing area in mm.</summary>
    public double DrawingWidthMm => DrawingRightMm - DrawingLeftMm;

    /// <summary>Height of the active drawing area in mm.</summary>
    public double DrawingHeightMm => DrawingTopMm - DrawingBottomMm;

    /// <summary>The world bounding rectangle of the title block in mm.</summary>
    public Rect2 TitleBlockBoundsMm => HasTitleBlock
        ? new Rect2(DrawingRightMm - TitleBlockWidthMm, DrawingBottomMm, DrawingRightMm, DrawingBottomMm + TitleBlockHeightMm)
        : default;
}
