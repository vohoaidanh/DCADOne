// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>The corner of the drawing area a <see cref="PageBlock"/> is placed against (CR-34).</summary>
public enum BlockAnchor
{
    BottomRight,
    BottomLeft,
    TopRight,
    TopLeft,
}

/// <summary>
/// CR-34: one block of a page template - the title block, a revision table, a notes box. A template is the paper, the zone
/// grid and a list of blocks; what a block holds is the block's own business (<see cref="CellBlock"/>, <see cref="TableBlock"/>),
/// so a new kind of block is a new subtype, a painter and a mapper entry - nothing else changes.
/// <para>
/// Placement is data too: the block's <see cref="Anchor"/> corner sits <see cref="OffsetXMm"/> / <see cref="OffsetYMm"/>
/// inside the same corner of the drawing area. Inside a block, coordinates are in mm from its top left corner, y down
/// (how a form is laid out); <see cref="SheetTemplate.BoundsOf"/> gives the block's place on the paper.
/// </para>
/// </summary>
public abstract record PageBlock
{
    /// <summary>Unique within the template.</summary>
    public required string Id { get; init; }

    /// <summary>What the block is for: <see cref="PageBlockRoles.TitleBlock"/> marks the one the sheet's properties open on a
    /// double click; empty for any other.</summary>
    public string Role { get; init; } = string.Empty;

    public BlockAnchor Anchor { get; init; } = BlockAnchor.BottomRight;

    /// <summary>Distance from the anchor corner, along x, towards the inside of the drawing area.</summary>
    public double OffsetXMm { get; init; }

    /// <summary>Distance from the anchor corner, along y, towards the inside of the drawing area.</summary>
    public double OffsetYMm { get; init; }

    public abstract double WidthMm { get; }

    public abstract double HeightMm { get; }
}

/// <summary>Well-known <see cref="PageBlock.Role"/> values.</summary>
public static class PageBlockRoles
{
    public const string TitleBlock = "titleblock";
}
