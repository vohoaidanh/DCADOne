// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Frames;

namespace Dcad.Modules.Library.PlotFrames.Editing;

/// <summary>
/// ADR 0022 D2b: the plot frame as a host of the drawing kit - its elements on the paper (<see cref="ElementDrawing{T}"/>), and its title
/// block placements as items of its own, locked: a title block is changed in its own editor (CR-35 step 7).
/// </summary>
public sealed class FrameDrawing(FrameEditSession session)
    : ElementDrawing<PlotFrame>(session, FrameEdits.Elements, f => new Rect2(0, 0, f.Format.WidthMm, f.Format.HeightMm))
{
    /// <summary>Title block placements are named <c>titleblock:&lt;index&gt;</c>, so they never meet an element's id.</summary>
    public const string PlacementPrefix = "titleblock:";

    /// <summary>The id is a title block placement's, not an element's.</summary>
    public static bool IsPlacement(string id) => id is not null && id.StartsWith(PlacementPrefix, StringComparison.Ordinal);

    protected override IEnumerable<DrawingItem> OwnItems(PlotFrame state)
    {
        for (var i = 0; i < state.TitleBlocks.Count; i++)
        {
            var box = state.BoundsOf(state.TitleBlocks[i]);
            var outline = new RectanglePrimitive(new Point2(box.MinX, box.MinY), new Point2(box.MaxX, box.MaxY));
            yield return new DrawingItem(PlacementPrefix + i.ToString(CultureInfo.InvariantCulture), outline, DrawingItemAccess.Locked);
        }
    }
}
