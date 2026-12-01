// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// CR-36 c: one line of an editor's Structure list - a heading (Page format, Title blocks, Elements) or a thing on the page (a title block
/// placement, an element) by the drawing's item id, so choosing the line selects it on the canvas and the other way round.
/// </summary>
/// <param name="ItemId">The drawing item it names; null for a heading (choosing it clears the selection, the page's sections show).</param>
/// <param name="Label">What it is.</param>
/// <param name="Detail">A second word: a title block's state, a text's words; empty for none.</param>
/// <param name="IsLocked">The element is locked.</param>
public sealed record StructureNode(string? ItemId, string Label, string Detail = "", bool IsLocked = false)
{
    public bool IsHeading => ItemId is null;

    public bool HasDetail => Detail.Length > 0;

    /// <summary>A heading and one line per element, in drawing order.</summary>
    public static IEnumerable<StructureNode> Elements(IReadOnlyList<FrameElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        yield return new StructureNode(null, PlotFrameStrings.StructureElements, elements.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var element in elements)
        {
            var (kind, detail) = element switch
            {
                TextElement t => (DrawingStrings.ShapeText, t.Text),
                LineElement => (DrawingStrings.ShapeLine, string.Empty),
                PolylineElement => (DrawingStrings.ShapePolyline, string.Empty),
                RectangleElement => (DrawingStrings.ShapeRectangle, string.Empty),
                CircleElement => (DrawingStrings.ShapeCircle, string.Empty),
                ArcElement => (DrawingStrings.ShapeArc, string.Empty),
                _ => (element.GetType().Name, string.Empty),
            };
            yield return new StructureNode(element.Id, kind, detail, element.Locked);
        }
    }
}
