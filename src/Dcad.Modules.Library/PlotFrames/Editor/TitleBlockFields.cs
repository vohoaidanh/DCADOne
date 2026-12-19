// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames.Editing;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>
/// CR-35 step 7: the title blocks of a plot frame in the Properties column - the frame's section (add a block of the library, update
/// every copy from the library) and the section of a selected placement (its corner, offsets, update, remove). The library is asked each
/// time a field is read, so a block saved meanwhile is offered at once.
/// </summary>
public static class TitleBlockFields
{
    private static readonly (PlacementCorner Corner, Func<string> Name)[] Corners =
    [
        (PlacementCorner.BottomRight, () => PlotFrameStrings.CornerBottomRight), (PlacementCorner.BottomLeft, () => PlotFrameStrings.CornerBottomLeft),
        (PlacementCorner.TopRight, () => PlotFrameStrings.CornerTopRight), (PlacementCorner.TopLeft, () => PlotFrameStrings.CornerTopLeft),
    ];

    /// <summary>The frame's own section: update the blocks (one is added from the gallery, CR-36 d).</summary>
    public static EditorSection<PlotFrame> Frame(Func<IReadOnlyList<TitleBlock>> library)
    {
        ArgumentNullException.ThrowIfNull(library);
        return new EditorSection<PlotFrame>("titleBlocks", () => PlotFrameStrings.SectionTitleBlocks,
        [
            EditorFields.Action<PlotFrame>("updateAll", () => PlotFrameStrings.ActionUpdateAllFromLibrary,
                _ => FrameEdits.UpdateTitleBlocks(library()), f => FrameEdits.Outdated(f, library()).Count > 0),
        ]);
    }

    /// <summary>The section of the placement an item id names; null when the frame has none by that id.</summary>
    public static EditorSection<PlotFrame>? Placement(PlotFrame frame, string id, Func<IReadOnlyList<TitleBlock>> library, Action<string> open)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(open);
        if (FrameDrawing.PlacementIndex(frame, id) < 0)
        {
            return null;
        }

        int Index(PlotFrame f) => FrameDrawing.PlacementIndex(f, id);
        TitleBlockPlacement? Of(PlotFrame f) => Index(f) is >= 0 and var i ? f.TitleBlocks[i] : null;
        return new EditorSection<PlotFrame>("titleBlock", () => PlotFrameStrings.SectionTitleBlock,
        [
            EditorFields.ReadOnly<PlotFrame>("block", () => PlotFrameStrings.FieldBlock, f => Of(f) is { } p ? Describe(p.Block) : string.Empty),
            EditorFields.Action<PlotFrame>("edit", () => PlotFrameStrings.ActionEditTitleBlock, _ =>
            {
                open(id);
                return null; // nothing of the frame changes before the block is saved
            }),
            new("corner", () => PlotFrameStrings.FieldCorner, FieldKind.Choice, f => Of(f) is { } p ? Corners.First(c => c.Corner == p.Corner).Name() : string.Empty,
                (f, text) => FieldWrites.Of(Corners.FirstOrDefault(c => c.Name() == text) is { Name: not null } c && Index(f) >= 0 ? FrameEdits.TitleBlockCorner(Index(f), c.Corner, text) : null),
                Choices: () => [.. Corners.Select(c => c.Name())]),
            EditorFields.Number<PlotFrame>("offsetX", () => PlotFrameStrings.FieldOffsetX, f => Of(f)?.OffsetXMm ?? 0,
                v => new FrameEdit(PlotFrameStrings.Format(PlotFrameStrings.EditDescription, PlotFrameStrings.FieldOffsetX, EditorFields.Show(v)), f => Index(f) is >= 0 and var i ? FrameEdits.WithPlacement(f, i, p => p with { OffsetXMm = v }) : f), 0, 5000, "mm"),
            EditorFields.Number<PlotFrame>("offsetY", () => PlotFrameStrings.FieldOffsetY, f => Of(f)?.OffsetYMm ?? 0,
                v => new FrameEdit(PlotFrameStrings.Format(PlotFrameStrings.EditDescription, PlotFrameStrings.FieldOffsetY, EditorFields.Show(v)), f => Index(f) is >= 0 and var i ? FrameEdits.WithPlacement(f, i, p => p with { OffsetYMm = v }) : f), 0, 5000, "mm"),
            EditorFields.Action<PlotFrame>("update", () => PlotFrameStrings.ActionUpdateFromLibrary,
                f => Index(f) is >= 0 and var i ? FrameEdits.UpdateTitleBlocks(library(), i) : null,
                f => Index(f) is >= 0 and var i && FrameEdits.Outdated(f, library()).Contains(i)),
            EditorFields.Action<PlotFrame>("remove", () => PlotFrameStrings.ActionRemove,
                f => Index(f) is >= 0 and var i ? FrameEdits.RemoveTitleBlocks(PlotFrameStrings.Format(PlotFrameStrings.StepRemoveTitleBlock, f.TitleBlocks[i].Block.Id), [i]) : null),
        ]);
    }

    private static string Describe(TitleBlock block) =>
        string.IsNullOrWhiteSpace(block.Description) ? block.Id : block.Id + " - " + block.Description;
}
