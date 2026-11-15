// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>The kind of value an attribute holds.</summary>
public enum AttributeKind
{
    Number,
    Text,
    Choice,
}

/// <summary>
/// The definition of a part attribute (CORE-B7, PE-09): library metadata read from <c>attribute-defs.json</c>, never
/// part data - <see cref="Part.Attributes"/> stays a plain key / value map. It says which categories have the attribute,
/// its name, its unit, whether a part is <see cref="Completeness.Complete"/> without it, and how a typed value is kept.
/// </summary>
public sealed record AttributeDef(string Key, AttributeKind Kind)
{
    /// <summary>The unit of a number (<c>A</c>, <c>V</c>, <c>W</c>…), typed after the number or left out.</summary>
    public string? Unit { get; init; }

    /// <summary>The name by language (<c>en</c>, <c>vi</c>…).</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    public ValueList<PartCategory> Categories { get; init; } = [];

    /// <summary>A part of these categories is not complete while the attribute is empty.</summary>
    public bool Required { get; init; }

    /// <summary>The values a <see cref="AttributeKind.Choice"/> takes.</summary>
    public ValueList<string> Choices { get; init; } = [];

    public bool AppliesTo(PartCategory category) => Categories.Contains(category);

    /// <summary>The name in <paramref name="language"/>, else the English one, else the key.</summary>
    public string NameIn(string language) =>
        Names.TryGetValue(language, out var name) && name.Length > 0 ? name
        : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
        : Key;

    /// <summary>
    /// The value to keep for <paramref name="typed"/>, or null when it is not one: a number is kept invariant and without
    /// its unit (<c>7,5 A</c> → <c>7.5</c>; negative numbers are refused), a choice must be one of
    /// <see cref="Choices"/>, a text is trimmed. Empty stays empty (the attribute is cleared).
    /// </summary>
    public string? ParseValue(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var text = typed.Trim();
        if (text.Length == 0)
        {
            return string.Empty;
        }

        switch (Kind)
        {
            case AttributeKind.Choice:
                return Choices.Contains(text) ? text : null;
            case AttributeKind.Number:
                if (Unit is { Length: > 0 } unit && text.EndsWith(unit, StringComparison.Ordinal))
                {
                    text = text[..^unit.Length].TrimEnd();
                }

                return double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                    ? number.ToString(CultureInfo.InvariantCulture)
                    : null;
            default:
                return text;
        }
    }
}
