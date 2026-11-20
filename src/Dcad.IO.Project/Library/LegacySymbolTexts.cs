// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.IO.Project.Library;

/// <summary>
/// CR-19: a symbol written before its texts had fields kept its one second line in its extension data
/// (<c>dcad.ui.text.second</c>), and the tag's and that line's offsets (<c>dcad.ui.text.tag</c>, <c>.second-offset</c>). The line
/// chosen is read into <see cref="SymbolInstance.Texts"/>; the offsets were on the page, from a default place, so they cannot follow
/// the symbol when it turns and are dropped - those texts go back to their default places. All three keys are removed (no migrator,
/// CR-04).
/// </summary>
internal static class LegacySymbolTexts
{
    private const string TagOffset = "dcad.ui.text.tag";
    private const string SecondOffset = "dcad.ui.text.second-offset";
    private const string SecondLine = "dcad.ui.text.second";

    public static SymbolInstance WithLegacyTexts(this SymbolInstance symbol)
    {
        if (!symbol.Ext.ContainsKey(TagOffset) && !symbol.Ext.ContainsKey(SecondOffset) && !symbol.Ext.ContainsKey(SecondLine))
        {
            return symbol;
        }

        var texts = symbol.Texts;
        var chosen = symbol.Ext.TryGetValue(SecondLine, out var json) ? json.Trim('"') : null;
        var field = chosen switch
        {
            "description" => TextField.Description,
            "part" => TextField.Part,
            _ => TextField.Value,
        };
        bool? shown = chosen switch { null => null, "none" => false, _ => true };
        if (shown is not null && !texts.ContainsKey(field))
        {
            texts = texts.SetItem(field, new SymbolText { Shown = shown });
        }

        return symbol with { Texts = texts, Ext = symbol.Ext.Remove(TagOffset).Remove(SecondOffset).Remove(SecondLine) };
    }
}
