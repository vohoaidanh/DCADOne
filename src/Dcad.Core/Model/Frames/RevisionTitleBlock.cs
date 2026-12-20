// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// CR-52: the title blocks dcad ships with the revision history in them: the <see cref="StandardTitleBlock"/> with the history joined
/// to its left side and as high as it, or, where the paper is too narrow for that, on top of it.
/// </summary>
public static class RevisionTitleBlock
{
    /// <summary>A3 and larger: 310 x 40 mm, seven rows.</summary>
    public const string Id = "dcad/iso7200-revisions";

    /// <summary>A4 landscape, from edge to edge of its drawing area: 262 x 35 mm, six rows.</summary>
    public const string A4Id = "dcad/iso7200-revisions-a4";

    /// <summary>A4 portrait: four rows on top of a title block of 175 x 35 mm.</summary>
    public const string A4PortraitId = "dcad/iso7200-revisions-a4-portrait";

    private const double ToleranceMm = 1e-6;

    /// <summary>The blocks, the widest first.</summary>
    public static IReadOnlyList<TitleBlock> Shipped { get; } =
    [
        Beside(Id, "ISO 7200 title block with revision history", historyWidthMm: 130, widthMm: 180, heightMm: 40),
        Beside(A4Id, "ISO 7200 title block with revision history, A4 landscape", historyWidthMm: 82, widthMm: 180, heightMm: 35),
        OnTop(A4PortraitId, "ISO 7200 title block with revision history, A4 portrait", rows: 4, widthMm: 175, heightMm: 35),
    ];

    /// <summary>The block for a page of <paramref name="format"/>: the widest that fits its drawing area, else the title block alone.</summary>
    public static TitleBlock For(PageFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        return Shipped.FirstOrDefault(b => b.WidthMm <= format.DrawingWidthMm + ToleranceMm) ?? StandardTitleBlock.Create();
    }

    private static TitleBlock Beside(string id, string description, double historyWidthMm, double widthMm, double heightMm)
    {
        var rows = (int)Math.Round((heightMm - RevisionHistoryBlock.HeaderHeightMm) / RevisionHistoryBlock.RowHeightMm);
        return new TitleBlock
        {
            Id = id,
            Description = description,
            WidthMm = historyWidthMm + widthMm,
            HeightMm = heightMm,
            Elements = [.. RevisionHistoryBlock.Draw(rows, historyWidthMm, 0, 0, "revisions-"), .. StandardTitleBlock.Draw(widthMm, heightMm, left: historyWidthMm)],
        };
    }

    private static TitleBlock OnTop(string id, string description, int rows, double widthMm, double heightMm) =>
        new()
        {
            Id = id,
            Description = description,
            WidthMm = widthMm,
            HeightMm = heightMm + RevisionHistoryBlock.HeightOf(rows),
            Elements = [.. RevisionHistoryBlock.Draw(rows, widthMm, 0, heightMm, "revisions-"), .. StandardTitleBlock.Draw(widthMm, heightMm, left: 0)],
        };
}
