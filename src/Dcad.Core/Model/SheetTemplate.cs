// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Paper size, zone grid and title block fields of a sheet (ISO 5457 / ISO 7200 defaults).</summary>
public sealed record SheetTemplate
{
    public required string Id { get; init; }

    /// <summary>CR-34: what the template is for, one line (a library template is listed with it).</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>CR-34: display names by two-letter language code; <see cref="NameFor"/> falls back to English, then to the id.</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>CR-34: the id of the library this copy came from; null for a template made in the project. Never written to a
    /// library file (the file's place says it).</summary>
    public string? SourceLibrary { get; init; }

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

    /// <summary>The name to list the template under in <paramref name="language"/> (two letters): its own, else English, else the id.</summary>
    public string NameFor(string? language)
    {
        var code = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim().ToLowerInvariant();
        return Names.TryGetValue(code, out var own) && own.Length > 0 ? own
            : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
            : Id;
    }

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

    /// <summary>
    /// CR-34: the blocks this template puts on the page (title block, revision table, ...). Empty = the standard title block
    /// when <see cref="HasTitleBlock"/> (sized by <see cref="TitleBlockWidthMm"/> / <see cref="TitleBlockHeightMm"/>), so a
    /// template that says nothing about blocks looks as it always did; a template with blocks of its own is drawn from them alone.
    /// </summary>
    public ValueList<PageBlock> Blocks { get; init; } = [];

    /// <summary>The blocks drawn on a page of this template, in drawing order.</summary>
    public IReadOnlyList<PageBlock> EffectiveBlocks =>
        Blocks.Count > 0 ? Blocks : HasTitleBlock ? [StandardTitleBlock.Create(TitleBlockWidthMm, TitleBlockHeightMm)] : [];

    /// <summary>The place of <paramref name="block"/> on the paper, in world mm (its anchor corner of the drawing area, moved
    /// inside by the block's offsets).</summary>
    public Rect2 BoundsOf(PageBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var minX = block.Anchor is BlockAnchor.BottomRight or BlockAnchor.TopRight
            ? DrawingRightMm - block.OffsetXMm - block.WidthMm
            : DrawingLeftMm + block.OffsetXMm;
        var minY = block.Anchor is BlockAnchor.BottomRight or BlockAnchor.BottomLeft
            ? DrawingBottomMm + block.OffsetYMm
            : DrawingTopMm - block.OffsetYMm - block.HeightMm;
        return new Rect2(minX, minY, minX + block.WidthMm, minY + block.HeightMm);
    }

    /// <summary>The block under <paramref name="point"/> (the last drawn, so the one on top), or null.</summary>
    public PageBlock? BlockAt(Point2 point) => EffectiveBlocks.LastOrDefault(b => BoundsOf(b).Contains(point));

    /// <summary>The world bounding rectangle of the title block in mm (the block with the title block role); empty when there is none.</summary>
    public Rect2 TitleBlockBoundsMm =>
        EffectiveBlocks.FirstOrDefault(b => b.Role == PageBlockRoles.TitleBlock) is { } block ? BoundsOf(block) : default;
}
