// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

namespace Dcad.Core.Model;

/// <summary>What a drawing of a wire remembers about its number, in <see cref="WireGraphic.Ext"/> (WR-16, docs/ui/decisions.md: a wire can be drawn on several pages): how far along it was dragged from its default place.</summary>
public static class WireTexts
{
    public const string LabelOffsetKey = "dcad.ui.label";

    /// <summary>The offset in millimetres along the wire; none when absent or unreadable, because Ext is any JSON.</summary>
    public static double LabelOffsetOf(WireGraphic graphic)
    {
        ArgumentNullException.ThrowIfNull(graphic);
        return graphic.Ext.TryGetValue(LabelOffsetKey, out var json)
               && double.TryParse(json, NumberStyles.Float, CultureInfo.InvariantCulture, out var offset)
               && double.IsFinite(offset)
            ? offset
            : 0;
    }

    public static string LabelOffsetJson(double offset) => offset.ToString(CultureInfo.InvariantCulture);
}
