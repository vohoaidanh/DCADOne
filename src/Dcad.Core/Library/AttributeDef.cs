// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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
    /// <summary>CR-19: what a number measures, a <see cref="Library.Quantities"/> id (<c>current</c>); null = a plain number.</summary>
    public string? Quantity { get; init; }

    /// <summary>The unit a value is shown in (<c>mA</c>); null = the unit that reads best.</summary>
    public string? DisplayUnit { get; init; }

    /// <summary>The name by language (<c>en</c>, <c>vi</c>…).</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    public ValueList<ProductGroupId> Categories { get; init; } = [];

    /// <summary>A part of these categories is not complete while the attribute is empty.</summary>
    public bool Required { get; init; }

    /// <summary>The values a <see cref="AttributeKind.Choice"/> takes.</summary>
    public ValueList<string> Choices { get; init; } = [];

    /// <summary>True for a part of one of <see cref="Categories"/> or of a group under one of them.</summary>
    public bool AppliesTo(ProductGroupId group) => Categories.Any(group.IsWithin);

    /// <summary>The name in <paramref name="language"/>, else the English one, else the key.</summary>
    public string NameIn(string language) =>
        Names.TryGetValue(language, out var name) && name.Length > 0 ? name
        : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
        : Key;

    /// <summary>
    /// The value to keep for <paramref name="typed"/>, or null when it is not one: a number is read in any unit of its
    /// quantity and kept invariant in the base unit (<c>7,5 A</c> → <c>7.5</c>, <c>20 mA</c> → <c>0.02</c>, CR-19), a choice
    /// must be one of <see cref="Choices"/>, a text is trimmed. Empty stays empty (the attribute is cleared).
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
                return QuantityValue.TryParse(QuantityOrNumber, text, out var value) ? value : null;
            default:
                return text;
        }
    }

    /// <summary>The quantity of a number attribute; null for a plain number or another kind.</summary>
    public Quantity? QuantityOf() => Kind == AttributeKind.Number && Quantities.TryGet(Quantity, out var quantity) ? quantity : null;

    /// <summary>The unit shown after the name in a form (<c>A</c>); null when the attribute has none.</summary>
    public string? UnitLabel() => QuantityOf() is { } quantity ? DisplayUnit ?? quantity.BaseUnit : null;

    /// <summary>A stored value as shown (<c>20 mA</c>) - in <paramref name="unit"/> when given (the project's, CR-24), else in
    /// the definition's <see cref="DisplayUnit"/>, else in the unit that reads best; text and choices as they are.</summary>
    public string FormatValue(string stored, string? unit = null) =>
        Kind == AttributeKind.Number ? QuantityValue.Format(QuantityOrNumber, stored, unit ?? DisplayUnit) : stored;

    private Quantity QuantityOrNumber => QuantityOf() ?? Quantities.Number;
}
