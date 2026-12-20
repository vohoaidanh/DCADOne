// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// CR-35: the frame of a page, as EPLAN calls it - a <see cref="PageFormat"/> (paper, margins, reference grid), the title blocks put
/// on it and the elements drawn on it (a logo, a note). A page names one by id; a project holds a copy of every one it uses.
/// </summary>
public sealed record PlotFrame
{
    public required string Id { get; init; }

    /// <summary>What the frame is for, one line (a library frame is listed with it).</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Display names by two-letter language code; <see cref="NameFor"/> falls back to English, then to the id.</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>The id of the library this copy came from; null for a frame made in the project. Never written to a library file
    /// (the file's place says it).</summary>
    public string? SourceLibrary { get; init; }

    public required PageFormat Format { get; init; }

    /// <summary>The title blocks, in drawing order.</summary>
    public ValueList<TitleBlockPlacement> TitleBlocks { get; init; } = [];

    /// <summary>The elements drawn on the page itself, in drawing order, under the title blocks.</summary>
    public ValueList<FrameElement> Elements { get; init; } = [];

    /// <summary>The name to list the frame under in <paramref name="language"/> (two letters): its own, else English, else the id.</summary>
    public string NameFor(string? language)
    {
        var code = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim().ToLowerInvariant();
        return Names.TryGetValue(code, out var own) && own.Length > 0 ? own
            : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
            : Id;
    }

    /// <summary>The place of <paramref name="placement"/> on the paper, in world mm.</summary>
    public Rect2 BoundsOf(TitleBlockPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        var block = placement.Block;
        var minX = placement.Corner is PlacementCorner.BottomRight or PlacementCorner.TopRight
            ? Format.DrawingRightMm - placement.OffsetXMm - block.WidthMm
            : Format.DrawingLeftMm + placement.OffsetXMm;
        var minY = placement.Corner is PlacementCorner.BottomRight or PlacementCorner.BottomLeft
            ? Format.DrawingBottomMm + placement.OffsetYMm
            : Format.DrawingTopMm - placement.OffsetYMm - block.HeightMm;
        return new Rect2(minX, minY, minX + block.WidthMm, minY + block.HeightMm);
    }

    /// <summary>
    /// <paramref name="placement"/> with the offsets that put its block's lower left corner at <paramref name="lowerLeft"/> (world mm),
    /// measured from its own corner - the inverse of <see cref="BoundsOf"/>.
    /// </summary>
    public TitleBlockPlacement PlacedAt(TitleBlockPlacement placement, Point2 lowerLeft)
    {
        ArgumentNullException.ThrowIfNull(placement);
        var block = placement.Block;
        var right = placement.Corner is PlacementCorner.BottomRight or PlacementCorner.TopRight;
        var bottom = placement.Corner is PlacementCorner.BottomRight or PlacementCorner.BottomLeft;
        return placement with
        {
            OffsetXMm = right ? Format.DrawingRightMm - block.WidthMm - lowerLeft.X : lowerLeft.X - Format.DrawingLeftMm,
            OffsetYMm = bottom ? lowerLeft.Y - Format.DrawingBottomMm : Format.DrawingTopMm - block.HeightMm - lowerLeft.Y,
        };
    }

    /// <summary>The title block under <paramref name="point"/> (the last drawn, so the one on top), or null.</summary>
    public TitleBlockPlacement? PlacementAt(Point2 point) => TitleBlocks.LastOrDefault(p => BoundsOf(p).Contains(point));

    /// <summary>CR-52: <paramref name="point"/> is on the revision history of a title block.</summary>
    public bool HasRevisionHistoryAt(Point2 point)
    {
        if (PlacementAt(point) is not { } placement || placement.Block.RevisionHistoryArea is not { } area)
        {
            return false;
        }

        var origin = BoundsOf(placement);
        return area.Contains(new Point2(point.X - origin.MinX, point.Y - origin.MinY));
    }
}
