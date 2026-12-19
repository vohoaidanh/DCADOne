// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Frames;

namespace Dcad.Modules.Library.PlotFrames.Editing;

/// <summary>
/// ADR 0022 D2b / CR-35 step 7: the plot frame as a host of the drawing kit - its elements on the paper (<see cref="ElementDrawing{T}"/>),
/// and its title block placements as items of its own: picked by their outline, moved (their offsets follow, measured from their corner)
/// and deleted with the elements in one step, kept inside the drawing area, never turned or copied - a block's drawing is changed in the
/// title block editor.
/// </summary>
public sealed class FrameDrawing(FrameEditSession session)
    : ElementDrawing<PlotFrame>(session, FrameEdits.Elements, f => new Rect2(0, 0, f.Format.WidthMm, f.Format.HeightMm))
{
    /// <summary>Title block placements are named <c>titleblock:&lt;block id&gt;</c> (<c>#2</c>, <c>#3</c> for a second, third copy of a
    /// block), so they never meet an element's id and keep their name when another placement goes.</summary>
    public const string PlacementPrefix = "titleblock:";

    /// <summary>CR-36 d: the library title block in hand - what the tool <see cref="TitleBlockTool.ToolId"/> places; null for none.</summary>
    public TitleBlock? InHand { get; set; }

    /// <summary>The block in hand was put somewhere.</summary>
    public event EventHandler<TitleBlockPlacement>? BlockPlaced;

    public override IDrawTool? CreateTool(string id) =>
        id == TitleBlockTool.ToolId && InHand is { } block && !Session.IsReadOnly
            ? new TitleBlockTool(() => Session.State, block, placement => BlockPlaced?.Invoke(this, placement))
            : base.CreateTool(id);

    /// <summary>The id is a title block placement's, not an element's.</summary>
    public static bool IsPlacement(string id) => id is not null && id.StartsWith(PlacementPrefix, StringComparison.Ordinal);

    /// <summary>The item id of the placement at <paramref name="index"/>.</summary>
    public static string PlacementId(PlotFrame frame, int index)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var id = frame.TitleBlocks[index].Block.Id;
        var copy = frame.TitleBlocks.Take(index).Count(p => p.Block.Id == id) + 1;
        return PlacementPrefix + id + (copy > 1 ? "#" + copy.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
    }

    /// <summary>The index of the placement an item id names; -1 for none.</summary>
    public static int PlacementIndex(PlotFrame frame, string id)
    {
        ArgumentNullException.ThrowIfNull(frame);
        for (var i = 0; i < frame.TitleBlocks.Count; i++)
        {
            if (PlacementId(frame, i) == id)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>A title block is moved, never reshaped on the page: its size is the block's own.</summary>
    public override bool CanReshape(DrawingItem item) => item is not null && !IsPlacement(item.Id);

    /// <summary>The drawing area's corners and edge middles (the inner border), beside the paper's.</summary>
    protected override IEnumerable<ObjectSnapPoint> OwnSnapPoints(PlotFrame state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var f = state.Format;
        return ObjectSnaps.Border(new Rect2(f.DrawingLeftMm, f.DrawingBottomMm, f.DrawingRightMm, f.DrawingTopMm));
    }

    protected override IEnumerable<DrawingItem> OwnItems(PlotFrame state)
    {
        var access = Session.IsReadOnly ? DrawingItemAccess.Locked : DrawingItemAccess.Editable;
        for (var i = 0; i < state.TitleBlocks.Count; i++)
        {
            var box = state.BoundsOf(state.TitleBlocks[i]);
            var outline = new RectanglePrimitive(new Point2(box.MinX, box.MinY), new Point2(box.MaxX, box.MaxY));
            yield return new DrawingItem(PlacementId(state, i), outline, access);
        }
    }

    protected override DrawingReview ReviewOwn(DrawingEdit edit)
    {
        var frame = Session.State;
        return edit switch
        {
            ReplaceShapes or DuplicateItems when Placements(frame, edit).Count > 0 => DrawingReview.Refuse(PlotFrameStrings.TitleBlockNotTurned),
            MoveItems move when Placements(frame, edit).Any(i => !Inside(frame, frame.BoundsOf(frame.TitleBlocks[i]), move.By)) =>
                DrawingReview.Refuse(PlotFrameStrings.BlockOutsideArea),
            MoveEach each when PlacementOffsets(frame, each).Any(p => !Inside(frame, frame.BoundsOf(frame.TitleBlocks[p.Index]), p.By)) =>
                DrawingReview.Refuse(PlotFrameStrings.BlockOutsideArea),
            _ => DrawingReview.Accept(edit),
        };
    }

    protected override IEdit<PlotFrame>? OwnEdit(DrawingEdit edit)
    {
        var indexes = Placements(Session.State, edit);
        return indexes.Count == 0 ? null : edit switch
        {
            MoveItems move => FrameEdits.MoveTitleBlocks(edit.Description, indexes, move.By),
            MoveEach each => new Edit<PlotFrame>(edit.Description, frame => PlacementOffsets(Session.State, each)
                .Aggregate(frame, (state, p) => FrameEdits.MoveTitleBlocks(edit.Description, [p.Index], p.By).Apply(state))),
            DeleteItems => FrameEdits.RemoveTitleBlocks(edit.Description, indexes),
            _ => null, // a title block is not copied, reordered or locked here: it sits under the elements, as its block draws it
        };
    }

    private static List<int> Placements(PlotFrame frame, DrawingEdit edit)
    {
        IEnumerable<string> ids = edit switch
        {
            MoveItems move => move.Ids,
            MoveEach each => each.By.Keys,
            DeleteItems delete => delete.Ids,
            DuplicateItems copy => copy.Ids,
            ReplaceShapes replace => replace.Shapes.Keys,
            _ => [],
        };
        return [.. ids.Where(IsPlacement).Select(id => PlacementIndex(frame, id)).Where(i => i >= 0)];
    }

    /// <summary>The placements an align moves, with their own offsets.</summary>
    private static List<(int Index, Point2 By)> PlacementOffsets(PlotFrame frame, MoveEach each) =>
        [.. each.By.Where(p => IsPlacement(p.Key)).Select(p => (Index: PlacementIndex(frame, p.Key), p.Value)).Where(p => p.Index >= 0)];

    private static bool Inside(PlotFrame frame, Rect2 box, Point2 by)
    {
        const double Slack = 1e-6;
        var f = frame.Format;
        return box.MinX + by.X >= f.DrawingLeftMm - Slack && box.MaxX + by.X <= f.DrawingRightMm + Slack
            && box.MinY + by.Y >= f.DrawingBottomMm - Slack && box.MaxY + by.Y <= f.DrawingTopMm + Slack;
    }
}
