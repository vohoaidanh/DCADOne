// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>
/// The editing of one library title block (CR-35 step 7): an <see cref="EditSession{T}"/> of the block and the library it is saved to.
/// A title block lives in a library only; a plot frame holds copies of the blocks it places.
/// </summary>
/// <param name="block">The block as it is now (or as a new one starts).</param>
/// <param name="target">The library it is saved to.</param>
/// <param name="readOnly">Nothing can be edited (a library that cannot be written to).</param>
/// <param name="isNew">A block not saved yet: dirty from the start.</param>
public sealed class TitleBlockEditSession(TitleBlock block, PlotFrameTarget target, bool readOnly = false, bool isNew = false)
    : EditSession<TitleBlock>(block, readOnly, isNew)
{
    public PlotFrameTarget Target { get; } = target ?? throw new ArgumentNullException(nameof(target));

    /// <summary>CR-36 d: the block is a plot frame's own copy: it is saved into that frame, not into a library. Null for a library block.</summary>
    public TitleBlockHome? Home { get; init; }
}

/// <summary>
/// CR-36 d: the open plot frame editor a placed title block is edited for. <paramref name="FrameKey"/> is that editor's tab key,
/// <paramref name="PlacedId"/> the id the frame has the block under now.
/// </summary>
public sealed record TitleBlockHome(string FrameKey, string PlacedId);

/// <summary>The named edits of a title block: its size, its description and its drawn elements.</summary>
public static class TitleBlockEdits
{
    /// <summary>The elements of a title block and their named edits.</summary>
    public static ElementList<TitleBlock> Elements { get; } = new(b => b.Elements, (b, elements) => b with { Elements = elements });

    public static IEdit<TitleBlock> Width(double mm) => Size(PlotFrameStrings.FormWidth, mm, b => b with { WidthMm = mm });

    public static IEdit<TitleBlock> Height(double mm) => Size(PlotFrameStrings.FormHeight, mm, b => b with { HeightMm = mm });

    public static IEdit<TitleBlock> Description(string text) =>
        new Edit<TitleBlock>(PlotFrameStrings.Format(PlotFrameStrings.EditDescription, PlotFrameStrings.FormDescription, text), b => b with { Description = text.Trim() });

    private static Edit<TitleBlock> Size(string label, double value, Func<TitleBlock, TitleBlock> change) =>
        new(PlotFrameStrings.Format(PlotFrameStrings.EditDescription, label, EditorFields.Show(value)), change);
}

/// <summary>The sections of the Properties column of the title block editor, in order. Add a section, or a field to one, here.</summary>
public static class TitleBlockEditorSections
{
    private static EditorSection<TitleBlock> General { get; } = new("general", () => PlotFrameStrings.SectionGeneral,
    [
        EditorFields.ReadOnly<TitleBlock>("id", () => PlotFrameStrings.FormId, b => b.Id),
        new("description", () => PlotFrameStrings.FormDescription, FieldKind.Text, b => b.Description, (_, text) => FieldWrites.Of(TitleBlockEdits.Description(text))),
    ]);

    private static EditorSection<TitleBlock> Size { get; } = new("size", () => PlotFrameStrings.SectionSize,
    [
        EditorFields.Number<TitleBlock>("width", () => PlotFrameStrings.FormWidth, b => b.WidthMm, TitleBlockEdits.Width, 5, 1000, "mm"),
        EditorFields.Number<TitleBlock>("height", () => PlotFrameStrings.FormHeight, b => b.HeightMm, TitleBlockEdits.Height, 5, 1000, "mm"),
    ]);

    /// <summary>The sections, in order. Declared after them: static properties start in the order they are written.</summary>
    public static IReadOnlyList<EditorSection<TitleBlock>> All { get; } = [General, Size];
}

/// <summary>A title block shown on its own: a page exactly its size, with no margins and no reference grid, the block in its corner.</summary>
public static class TitleBlockPage
{
    public static PlotFrame For(TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return new PlotFrame
        {
            Id = block.Id,
            Format = new PageFormat
            {
                Paper = PlotFrameDraft.CustomPaperName,
                WidthMm = block.WidthMm,
                HeightMm = block.HeightMm,
                MarginLeftMm = 0,
                MarginTopMm = 0,
                MarginRightMm = 0,
                MarginBottomMm = 0,
                Grid = new ReferenceGrid { Columns = 0, Rows = 0, StripWidthMm = 0 },
            },
            TitleBlocks = [new TitleBlockPlacement { Block = block with { SourceLibrary = null }, Corner = PlacementCorner.BottomLeft }],
        };
    }

    public static Rect2 Extent(TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return new Rect2(0, 0, block.WidthMm, block.HeightMm);
    }
}
