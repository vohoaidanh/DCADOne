// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Library;

/// <summary>
/// Template parts for symbol-first drawing (ADR 0019, SF-03…SF-05): which part a symbol places, the part of a value
/// ("20 A") and the plain part of a symbol no library part claims. Pure functions; nothing here touches a document.
/// </summary>
public static class PartTemplates
{
    /// <summary>Attributes a derived part is read with when its template is not at hand (SF-08), with their quantity.</summary>
    private static readonly (string Attribute, Quantity Quantity)[] KnownValues =
    [
        ("rating", Quantities.Current), ("ratedCurrent", Quantities.Current), ("resistance", Quantities.Resistance), ("capacitance", Quantities.Capacitance),
        ("voltage", Quantities.Voltage), ("power", Quantities.Power),
    ];

    /// <summary>True when <paramref name="value"/> is a stored value: invariant numbers in the base unit (CR-19).</summary>
    public static bool IsValue(string? value) => QuantityValue.Numbers(value).Count > 0;

    /// <summary>The quantity of a template's value; a plain number when it names none or one not known.</summary>
    public static Quantity QuantityOf(Part template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return Quantities.TryGet(template.Template?.Quantity, out var quantity) ? quantity : Quantities.Number;
    }

    /// <summary>
    /// True for a part that stands in for a real one (SF-07): a template, a part derived from one, or a symbol's plain part.
    /// A device with such a part has "no real part assigned" yet.
    /// </summary>
    public static bool IsGeneric(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Template is not null || part.DerivedFrom is not null || part.Provenance is { Source: "symbol" };
    }

    /// <summary>The part placing <paramref name="symbol"/> alone uses, or null: the project's claim, then the catalog's (SF-03 step 1, MD-11).</summary>
    public static Part? DefaultFor(SymbolRef symbol, ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return Claims(document.LocalParts.Values, symbol)
               ?? Claims(catalog.Parts.Where(p => p.DefaultFor.Contains(symbol)).GroupBy(p => p.SourceLibrary).FirstOrDefault() ?? Enumerable.Empty<Part>(), symbol);
    }

    private static Part? Claims(IEnumerable<Part> parts, SymbolRef symbol) =>
        parts.Where(p => p.DefaultFor.Contains(symbol)).OrderBy(p => p.Id).FirstOrDefault();

    /// <summary>
    /// The plain part of a symbol no template claims: one connector port with one pin per symbol pin (SF-03 step 2), in the
    /// group its block starts (<see cref="ProductGroups.StartingWith"/>), else generic.
    /// </summary>
    public static Part Plain(LibrarySymbol symbol, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var part = new Part
        {
            Id = PartId.Parse($"local/{symbol.Id.Namespace}.{symbol.Id.Id}"),
            Manufacturer = "Local",
            Mpn = symbol.Id.Id,
            Description = symbol.DisplayName("en"),
            Group = ProductGroups.StartingWith(catalog, FunctionTypes.ForSymbol(symbol)) ?? ProductGroupId.Generic,
            ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Connector, Pins = ValueList.From(symbol.Pins.Select(p => new PinDef { Id = p.Id })) }],
            Functions =
            [
                new PartFunction
                {
                    Id = "symbol",
                    Type = FunctionTypes.ForSymbol(symbol),
                    Symbol = symbol.Id,
                    Points = ValueDictionary.Create(symbol.Pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.Id, new LocalPinRef("P", p.Id)))),
                },
            ],
            Provenance = new Provenance("symbol"),
        };

        return part with { Completeness = PartValidator.Validate(part).Completeness };
    }

    /// <summary>
    /// Reads what the user typed as a value of <paramref name="template"/>, in any unit of its quantity (<c>20 mA</c>,
    /// <c>4,7k</c>), into the stored form (CR-19). Empty text is accepted and means "no value" (<paramref name="value"/> is empty).
    /// </summary>
    public static bool TryNormalizeValue(Part template, string text, out string value, out string error)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(text);
        value = string.Empty;
        error = string.Empty;
        if (template.Template?.ValueAttribute is null)
        {
            error = $"{template.Id} takes no value.";
            return false;
        }

        var quantity = QuantityOf(template);
        if (!QuantityValue.TryParse(quantity, text, out value))
        {
            error = quantity.BaseUnit.Length > 0
                ? $"'{text.Trim()}' is not a value. Use a number with a unit of {quantity.Id} ({quantity.BaseUnit}), as 20 or 4.7k{quantity.BaseUnit}."
                : $"'{text.Trim()}' is not a value. Use a number, optionally with p, n, u, m, k, M or G (4.7k).";
            return false;
        }

        return true;
    }

    /// <summary>The part of <paramref name="template"/> with <paramref name="value"/> (already normalized): SF-05's table.</summary>
    public static Part Derive(Part template, string value)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (template.Template?.ValueAttribute is not { } attribute)
        {
            throw new ArgumentException($"{template.Id} is not a template with a value attribute.", nameof(template));
        }

        if (!IsValue(value))
        {
            throw new ArgumentException($"'{value}' is not a normalized value.", nameof(value));
        }

        var quantity = QuantityOf(template);
        var slug = QuantityValue.Compact(quantity, value).Replace("M", "mega", StringComparison.Ordinal).Replace("G", "giga", StringComparison.Ordinal).ToLowerInvariant();
        var attributes = template.Properties.ToDictionary();
        attributes[attribute] = value;

        var ports = template.ConnectionPoints;
        if (template.Template.PinRating && quantity == Quantities.Current && QuantityValue.Numbers(value) is [var rating, ..])
        {
            ports = ValueList.From(template.ConnectionPoints.Select(port => port with { Pins = ValueList.From(port.Pins.Select(pin => pin with { MaxCurrentA = rating })) }));
        }

        return template with
        {
            Id = PartId.Parse($"{template.Id.Value}_{slug}"),
            Mpn = $"{template.Mpn}_{slug}",
            Description = $"{template.Description} {QuantityValue.Format(quantity, value)}".Trim(),
            Properties = ValueDictionary.Create(attributes),
            ConnectionPoints = ports,
            Template = null,
            DefaultFor = [], // a derived part is placed through its template, never claimed on its own
            DerivedFrom = template.Id,
            Provenance = new Provenance("template") { License = template.Provenance?.License },
            SourceLibrary = null,
        };
    }

    /// <summary>The value of a derived part as shown ("20 A", "4.7 kΩ"; in the unit <paramref name="settings"/> give, CR-24);
    /// empty when the part has none.</summary>
    public static string DisplayValue(Part part, ProjectSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (part.DerivedFrom is null)
        {
            return string.Empty;
        }

        foreach (var (attribute, quantity) in KnownValues)
        {
            if (part.Properties.TryGetValue(attribute, out var value) && value.Length > 0)
            {
                return QuantityValue.Format(quantity, value, settings is null ? null : DisplayUnits.For(settings, quantity));
            }
        }

        return string.Empty;
    }

    /// <summary>The value of <paramref name="part"/> as shown, read with its <paramref name="template"/>'s attribute and unit.</summary>
    public static string DisplayValue(Part part, Part template, ProjectSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(template);
        return template.Template?.ValueAttribute is { } attribute && part.Properties.TryGetValue(attribute, out var value) && value.Length > 0
            ? QuantityValue.Format(QuantityOf(template), value, settings is null ? null : DisplayUnits.For(settings, QuantityOf(template)))
            : string.Empty;
    }
}
