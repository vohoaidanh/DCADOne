// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>How heavy a line of a block is drawn.</summary>
public enum BlockLineWeight
{
    Thin,
    Medium,
    Heavy,
}

/// <summary>How big the value of a cell is; the caption is always small.</summary>
public enum CellTextSize
{
    Normal,
    Large,
}

public enum BlockTextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>A line of a block, in the block's own coordinates (mm from its top left corner, y down).</summary>
public sealed record BlockLine(double X1, double Y1, double X2, double Y2, BlockLineWeight Weight = BlockLineWeight.Medium);

/// <summary>
/// A cell: a caption and a value in a rectangle. The caption is a translated fixed text (<see cref="CaptionKey"/>, a name
/// in the print language's captions) or a literal <see cref="Caption"/>; the value is an expression
/// (<c>{Project.Name}</c>, <c>{Sheet.Number}</c>, <c>{Revision|Rev.Index}</c> for "the first that has a value"),
/// and <see cref="Fallback"/> - an expression too - says what shows when the value is empty.
/// </summary>
public sealed record BlockCell
{
    public required double X { get; init; }

    public required double Y { get; init; }

    public required double Width { get; init; }

    public required double Height { get; init; }

    public string CaptionKey { get; init; } = string.Empty;

    public string Caption { get; init; } = string.Empty;

    public string Value { get; init; } = string.Empty;

    public string Fallback { get; init; } = string.Empty;

    public CellTextSize Size { get; init; }

    /// <summary>The value's height in mm when <see cref="Size"/> is not enough; null = by <see cref="Size"/>.</summary>
    public double? FontSizeMm { get; init; }

    public BlockTextAlign Align { get; init; }
}

/// <summary>A block drawn as a frame, lines and cells - the ISO 7200 title block is one.</summary>
public sealed record CellBlock : PageBlock
{
    public required double Width { get; init; }

    public required double Height { get; init; }

    public override double WidthMm => Width;

    public override double HeightMm => Height;

    /// <summary>Paper-coloured fill and a heavy outline round the block.</summary>
    public bool Frame { get; init; } = true;

    public ValueList<BlockLine> Lines { get; init; } = [];

    public ValueList<BlockCell> Cells { get; init; } = [];
}
