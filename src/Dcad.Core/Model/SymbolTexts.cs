// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.Json;

namespace Dcad.Core.Model;

/// <summary>
/// What a placed symbol remembers about its texts, in <see cref="SymbolInstance.Ext"/> (SY-12, SY-14): where the user
/// dragged them, as an offset from their default place, and which second line it shows.
/// </summary>
public static class SymbolTexts
{
    public const string TagOffsetKey = "dcad.ui.text.tag";
    public const string SecondOffsetKey = "dcad.ui.text.second-offset";
    public const string SecondLineKey = "dcad.ui.text.second";

    public const string SecondLineDescription = "description";
    public const string SecondLinePart = "part";

    /// <summary>The value of a part made from a template: "20 A" (SF-04).</summary>
    public const string SecondLineValue = "value";

    /// <summary>Stored when the user turned off the line a device with a value would show by default.</summary>
    public const string SecondLineNone = "none";

    /// <summary>The offset stored under <paramref name="key"/>; none when absent or unreadable, because Ext is any JSON a file may hold.</summary>
    public static Point2 OffsetOf(SymbolInstance symbol, string key)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        if (!symbol.Ext.TryGetValue(key, out var json))
        {
            return Point2.Origin;
        }

        try
        {
            using var parsed = JsonDocument.Parse(json);
            return parsed.RootElement.ValueKind == JsonValueKind.Object
                   && parsed.RootElement.TryGetProperty("x", out var x) && x.ValueKind == JsonValueKind.Number && x.TryGetDouble(out var dx) && double.IsFinite(dx)
                   && parsed.RootElement.TryGetProperty("y", out var y) && y.ValueKind == JsonValueKind.Number && y.TryGetDouble(out var dy) && double.IsFinite(dy)
                ? new Point2(dx, dy)
                : Point2.Origin;
        }
        catch (JsonException)
        {
            return Point2.Origin;
        }
    }

    public static string OffsetJson(Point2 offset) =>
        string.Create(CultureInfo.InvariantCulture, $"{{\"x\":{offset.X},\"y\":{offset.Y}}}");

    /// <summary>The chosen second line, or null; anything else a file holds shows nothing.</summary>
    public static string? SecondLineOf(SymbolInstance symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Ext.TryGetValue(SecondLineKey, out var json) ? json.Trim('"') switch
        {
            SecondLineDescription => SecondLineDescription,
            SecondLinePart => SecondLinePart,
            SecondLineValue => SecondLineValue,
            _ => null,
        } : null;
    }

    /// <summary>
    /// The second line the symbol shows: the chosen one, nothing after an explicit <see cref="SecondLineNone"/>, and the value
    /// when it chose nothing and its device's part has one (<paramref name="deviceHasValue"/>), as SF-04 asks.
    /// </summary>
    public static string? EffectiveSecondLine(SymbolInstance symbol, bool deviceHasValue)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Ext.ContainsKey(SecondLineKey) ? SecondLineOf(symbol) : deviceHasValue ? SecondLineValue : null;
    }
}
