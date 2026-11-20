// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// CR-19: an attribute a user adds to a part while designing it, from what they type - a name in any language and a value.
/// A value with a unit of a known quantity (<c>7,2 Ω</c>, <c>500 mA</c>) makes a number of that quantity; a plain number a
/// number; anything else a text. The key is made from the name (<c>Điện trở cuộn</c> → <c>dien-tro-cuon</c>), unique on the part.
/// </summary>
public static class FreeAttributes
{
    /// <summary>The definition and the stored value; null when the name or the value is empty.</summary>
    public static (AttributeDef Definition, string Value)? Read(string name, string typed, string language, IEnumerable<string> takenKeys)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(typed);
        ArgumentNullException.ThrowIfNull(takenKeys);
        var shown = name.Trim();
        var text = typed.Trim();
        if (shown.Length == 0 || text.Length == 0)
        {
            return null;
        }

        var key = KeyOf(shown, takenKeys.ToHashSet(StringComparer.Ordinal));
        var names = ValueDictionary.Create([new KeyValuePair<string, string>(string.IsNullOrEmpty(language) ? "en" : language, shown)]);
        if (QuantityOf(text) is { } quantity && QuantityValue.TryParse(quantity, text, out var stored))
        {
            return (new AttributeDef(key, AttributeKind.Number) { Quantity = quantity.Id, Names = names }, stored);
        }

        if (QuantityValue.TryParse(Quantities.Number, text, out var number) && double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            return (new AttributeDef(key, AttributeKind.Number) { Names = names }, number);
        }

        return (new AttributeDef(key, AttributeKind.Text) { Names = names }, text);
    }

    /// <summary>
    /// The quantity whose unit <paramref name="typed"/> ends with (its last value): a unit spelled out first (<c>m</c> is metres, <c>mm²</c>), then
    /// an SI prefix with a base unit (<c>mA</c>, <c>kΩ</c>); null for a number with no unit or a text.
    /// </summary>
    public static Quantity? QuantityOf(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var first = typed.Split('/')[^1].Trim(); // "12/24 V": the unit is on the last
        var unit = new string(first.SkipWhile(c => char.IsDigit(c) || c is '.' or ',' or '+' or '-').ToArray()).Trim();
        if (unit.Length == 0)
        {
            return null;
        }

        var spelled = Quantities.All.FirstOrDefault(q => q.Units.Any(u => u.Symbol == unit || u.Aliases.Contains(unit)));
        return spelled ?? Quantities.All.FirstOrDefault(q => q.Prefixed && unit.Length > 1 && QuantityValue.TryParse(q, "1" + unit, out _));
    }

    /// <summary>Lower-case letters and digits of the name without accents, words joined by <c>-</c>; a number added when taken.</summary>
    public static string KeyOf(string name, IReadOnlySet<string> taken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(taken);
        var plain = new StringBuilder();
        foreach (var c in name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            plain.Append(char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }

        var key = string.Join('-', plain.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (key.Length == 0)
        {
            key = "attr";
        }

        var unique = key;
        for (var n = 2; taken.Contains(unique); n++)
        {
            unique = key + "-" + n.ToString(CultureInfo.InvariantCulture);
        }

        return unique;
    }
}
