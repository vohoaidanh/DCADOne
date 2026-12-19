// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>The corner of the drawing area a <see cref="TitleBlockPlacement"/> sits against.</summary>
public enum PlacementCorner
{
    BottomRight,
    BottomLeft,
    TopRight,
    TopLeft,
}

/// <summary>
/// CR-35: a title block - the form of a drawing: lines, captions and texts that name the project, the page and the revisions - with
/// a size of its own, so one design serves every paper. It knows nothing of the paper it is put on.
/// </summary>
public sealed record TitleBlock
{
    /// <summary>The standard ISO 7200 block's id; a company's own is <c>namespace/name</c>.</summary>
    public required string Id { get; init; }

    public string Description { get; init; } = string.Empty;

    /// <summary>The library a library title block was read from (as <see cref="PlotFrame.SourceLibrary"/>); null for a copy in a plot
    /// frame or one being made. Not stored in any file.</summary>
    public string? SourceLibrary { get; init; }

    public required double WidthMm { get; init; }

    public required double HeightMm { get; init; }

    /// <summary>What the block draws, in order.</summary>
    public ValueList<FrameElement> Elements { get; init; } = [];

    /// <summary>CR-46: what dcad does not know of the fields this block prints - their names, whose value it is, how it is typed. Which
    /// fields it prints is read off its texts (<see cref="FrameFields.Of(TitleBlock)"/>).</summary>
    public ValueList<FrameField> OwnFields { get; init; } = [];
}

/// <summary>
/// Where a plot frame puts a title block: the block's <see cref="Corner"/> sits <see cref="OffsetXMm"/> / <see cref="OffsetYMm"/>
/// inside the same corner of the drawing area. The plot frame holds a copy of the block, so it is complete on its own.
/// </summary>
public sealed record TitleBlockPlacement
{
    public required TitleBlock Block { get; init; }

    public PlacementCorner Corner { get; init; } = PlacementCorner.BottomRight;

    public double OffsetXMm { get; init; }

    public double OffsetYMm { get; init; }
}
