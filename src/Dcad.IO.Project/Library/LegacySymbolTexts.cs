// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Library;

/// <summary>
/// CR-19: a symbol written before its texts had fields kept the tag's offset, its one second line and that line's offset in
/// its extension data (<c>dcad.ui.text.*</c>); they are read into <see cref="SymbolInstance.Texts"/> and dropped (no
/// migrator, CR-04). The second line sat under the tag and moved with it, so its offset takes the tag's too.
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
        var tag = OffsetOf(symbol, TagOffset);
        if (tag != Point2.Origin && !texts.ContainsKey(TextField.Tag))
        {
            texts = texts.SetItem(TextField.Tag, new SymbolText { Offset = tag });
        }

        var chosen = symbol.Ext.TryGetValue(SecondLine, out var json) ? json.Trim('"') : null;
        var field = chosen switch
        {
            "description" => TextField.Description,
            "part" => TextField.Part,
            _ => TextField.Value,
        };
        bool? shown = chosen switch { null => null, "none" => false, _ => true };
        var offset = OffsetOf(symbol, SecondOffset) + tag;
        var second = new SymbolText { Shown = shown, Offset = chosen == "none" ? Point2.Origin : offset };
        if (!second.IsDefault && !texts.ContainsKey(field))
        {
            texts = texts.SetItem(field, second);
        }

        return symbol with { Texts = texts, Ext = symbol.Ext.Remove(TagOffset).Remove(SecondOffset).Remove(SecondLine) };
    }

    private static Point2 OffsetOf(SymbolInstance symbol, string key)
    {
        if (!symbol.Ext.TryGetValue(key, out var json))
        {
            return Point2.Origin;
        }

        try
        {
            using var parsed = JsonDocument.Parse(json);
            var root = parsed.RootElement;
            return root.ValueKind == JsonValueKind.Object
                   && root.TryGetProperty("x", out var x) && x.TryGetDouble(out var dx) && double.IsFinite(dx)
                   && root.TryGetProperty("y", out var y) && y.TryGetDouble(out var dy) && double.IsFinite(dy)
                ? new Point2(dx, dy)
                : Point2.Origin;
        }
        catch (JsonException)
        {
            return Point2.Origin;
        }
        catch (InvalidOperationException)
        {
            return Point2.Origin;
        }
    }
}
