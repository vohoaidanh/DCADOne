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
/// CR-36 d: where a title block goes when it is dropped on a plot frame. It stays inside the drawing area, sits against the corner it is
/// nearest to, snaps to the borders and to the edges of the blocks already there, and goes beside them, not over them (a revision
/// history dropped on the title block stands on top of it).
/// </summary>
public static class TitleBlockPlacing
{
    /// <summary>How near an edge must be, in mm of paper, to snap to it.</summary>
    public const double SnapMm = 6;

    private const double Slack = 1e-6;

    /// <summary>The placement of <paramref name="block"/> with its middle at <paramref name="at"/>; null when the drawing area is too small for it.</summary>
    public static TitleBlockPlacement? At(PlotFrame frame, TitleBlock block, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(block);
        if (!Fits(frame, block))
        {
            return null;
        }

        var f = frame.Format;
        var (width, height) = (block.WidthMm, block.HeightMm);
        var (right, top) = (f.DrawingRightMm - width, f.DrawingTopMm - height); // the furthest the lower left corner may go
        var others = frame.TitleBlocks.Select(frame.BoundsOf).ToList();
        var x = Snap(at.X - (width / 2), f.DrawingLeftMm, right, others.SelectMany(o => new[] { o.MinX, o.MaxX - width, o.MaxX, o.MinX - width }));
        var y = Snap(at.Y - (height / 2), f.DrawingBottomMm, top, others.SelectMany(o => new[] { o.MinY, o.MaxY - height, o.MaxY, o.MinY - height }));

        var isLeft = x + (width / 2) < (f.DrawingLeftMm + f.DrawingRightMm) / 2;
        var isBottom = y + (height / 2) < (f.DrawingBottomMm + f.DrawingTopMm) / 2;
        y = Beside(others, new Rect2(x, y, x + width, y + height), isBottom, f.DrawingBottomMm, top);
        var corner = (isLeft, isBottom) switch
        {
            (true, true) => PlacementCorner.BottomLeft,
            (true, false) => PlacementCorner.TopLeft,
            (false, true) => PlacementCorner.BottomRight,
            _ => PlacementCorner.TopRight,
        };
        var placed = frame.PlacedAt(new TitleBlockPlacement { Block = block with { SourceLibrary = null }, Corner = corner }, new Point2(x, y));
        return placed with { OffsetXMm = Tidy(placed.OffsetXMm), OffsetYMm = Tidy(placed.OffsetYMm) };
    }

    /// <summary>The drawing area has room for the block.</summary>
    public static bool Fits(PlotFrame frame, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(block);
        return block.WidthMm <= frame.Format.DrawingWidthMm + Slack && block.HeightMm <= frame.Format.DrawingHeightMm + Slack;
    }

    /// <summary>Tenths of a mm, so an offset reads as it was meant (0.0000001 is 0).</summary>
    private static double Tidy(double offset) => Math.Max(0, Math.Round(offset, 1));

    /// <summary>The value kept between its limits, on the nearest edge (a limit, or one of <paramref name="edges"/>) that is near enough, else on a whole mm.</summary>
    private static double Snap(double value, double min, double max, IEnumerable<double> edges)
    {
        value = Math.Max(min, Math.Min(value, max));
        var near = edges.Append(min).Append(max).Where(e => e >= min - Slack && e <= max + Slack && Math.Abs(e - value) <= SnapMm).ToList();
        return near.Count > 0 ? near.MinBy(e => Math.Abs(e - value)) : Math.Max(min, Math.Min(Math.Round(value), max));
    }

    /// <summary>The lower edge that takes the box off the blocks it lies on, away from its corner; where there is no room it stays
    /// where it is (the user sees the overlap).</summary>
    private static double Beside(List<Rect2> others, Rect2 box, bool isBottom, double lowest, double highest)
    {
        var y = box.MinY;
        for (var i = 0; i <= others.Count; i++)
        {
            var lower = y;
            var covered = others.Where(o => box.MinX < o.MaxX - Slack && box.MaxX > o.MinX + Slack && lower < o.MaxY - Slack && lower + box.Height > o.MinY + Slack).ToList();
            if (covered.Count == 0)
            {
                return y;
            }

            y = isBottom ? covered.Max(o => o.MaxY) : covered.Min(o => o.MinY) - box.Height;
            if (y < lowest - Slack || y > highest + Slack)
            {
                break;
            }
        }

        return box.MinY;
    }
}

/// <summary>CR-36 d: a title block in hand. It shows the block's lines where a press would put it (<see cref="TitleBlockPlacing"/>); a press puts it there.</summary>
public sealed class TitleBlockTool(Func<PlotFrame> frame, TitleBlock block, Action<TitleBlockPlacement> place) : IDrawTool
{
    public const string ToolId = "titleblock";

    private TitleBlockPlacement? _at;

    public string Id => ToolId;

    public string Prompt => PlotFrameStrings.Format(
        TitleBlockPlacing.Fits(frame(), block) ? PlotFrameStrings.TitleBlockPlacePrompt : PlotFrameStrings.TitleBlockTooBig,
        string.IsNullOrWhiteSpace(block.Description) ? block.Id : block.Description);

    public IReadOnlyList<IReadOnlyList<Point2>> Preview
    {
        get
        {
            if (_at is not { } placement)
            {
                return [];
            }

            var box = frame().BoundsOf(placement);
            var by = new Point2(box.MinX, box.MinY);
            return
            [
                [new(box.MinX, box.MinY), new(box.MaxX, box.MinY), new(box.MaxX, box.MaxY), new(box.MinX, box.MaxY), new(box.MinX, box.MinY)],
                .. block.Elements.Where(e => e is not TextElement).Select(FrameShapes.Of).OfType<Primitive>()
                    .Select(shape => PrimitiveGrips.Outline(PrimitiveGeometry.Move(shape, by))),
            ];
        }
    }

    public bool IsBusy => false;

    public ToolResult? Press(Point2 at, ToolModifiers modifiers)
    {
        Hover(at, modifiers);
        if (_at is { } placement)
        {
            place(placement);
        }

        return null;
    }

    public void Hover(Point2 at, ToolModifiers modifiers) => _at = TitleBlockPlacing.At(frame(), block, at);

    public ToolResult? Key(ToolKey key) => null;

    public void Cancel() => _at = null;
}
