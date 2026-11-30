// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// TB-12: what a page's content does on another plot frame - the items that leave its drawing area, and the one move that brings
/// the whole content inside (everything moves together, so wires and texts keep their place to the symbols).
/// </summary>
public sealed class PageFrameFit
{
    private const double Step = 2.5;
    private const double Slack = 1e-6;

    private static readonly HashSet<string> ContentKinds = new(StringComparer.Ordinal)
    {
        EntityKind.Symbol, EntityKind.Wire, EntityKind.Label, EntityKind.Text, EntityKind.SheetGraphic,
    };

    private PageFrameFit(int outside, MoveSheetItems? moveInside)
    {
        Outside = outside;
        MoveInside = moveInside;
    }

    /// <summary>How many items of the page reach outside the new drawing area.</summary>
    public int Outside { get; }

    /// <summary>The move that brings the whole content inside; null when nothing is outside, when the content is larger than the
    /// drawing area, or when a locked item would have to move.</summary>
    public MoveSheetItems? MoveInside { get; }

    /// <summary>The page's content measured against the drawing area of <paramref name="frame"/>.</summary>
    public static PageFrameFit Of(Sheet sheet, ProjectDocument document, Dcad.Core.Library.IPartCatalog parts, PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(frame);
        var f = frame.Format;
        var area = new Rect2(f.DrawingLeftMm, f.DrawingBottomMm, f.DrawingRightMm, f.DrawingTopMm);
        var owners = SceneBuilder.Build(sheet, document, parts).Items
            .Where(i => ContentKinds.Contains(i.Owner.Kind))
            .GroupBy(i => i.Owner)
            .ToDictionary(g => g.Key, g => g.Select(i => i.Bounds).Aggregate((a, b) => a.Union(b)));
        var outside = owners.Count(o => !Inside(area, o.Value));
        if (outside == 0)
        {
            return new PageFrameFit(0, null);
        }

        var extent = owners.Values.Aggregate((a, b) => a.Union(b));
        if (extent.Width > area.Width + Slack || extent.Height > area.Height + Slack)
        {
            return new PageFrameFit(outside, null);
        }

        var by = new Point2(Shift(extent.MinX, extent.MaxX, area.MinX, area.MaxX), Shift(extent.MinY, extent.MaxY, area.MinY, area.MaxY));
        var movable = owners.Keys.Where(o => o.Kind != EntityKind.Wire).Concat(sheet.WireGraphics.Keys.Select(EntityRef.Of)).ToList();
        var targets = SheetMove.Targets(sheet, movable);
        var locked = movable.Count(o => o.Kind != EntityKind.WireGraphic) != targets.Count(t => t.Kind != EntityKind.WireGraphic);
        return new PageFrameFit(outside, locked ? null : new MoveSheetItems(sheet.Id, ValueList.From(targets), by));
    }

    private static bool Inside(Rect2 area, Rect2 box) =>
        box.MinX >= area.MinX - Slack && box.MaxX <= area.MaxX + Slack && box.MinY >= area.MinY - Slack && box.MaxY <= area.MaxY + Slack;

    /// <summary>The shift on one axis that brings [min, max] inside [low, high], on the page grid where that still fits.</summary>
    private static double Shift(double min, double max, double low, double high)
    {
        var by = min < low ? low - min : max > high ? high - max : 0;
        var snapped = Math.Sign(by) * Math.Ceiling(Math.Abs(by) / Step) * Step;
        return min + snapped >= low - Slack && max + snapped <= high + Slack ? snapped : by;
    }
}
