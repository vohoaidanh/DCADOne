// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Library;

/// <summary>
/// Template parts for symbol-first drawing (ADR 0019, SF-03…SF-05): which part a symbol places, the part of a value
/// ("20 A") and the plain part of a symbol no library part claims. Pure functions; nothing here touches a document.
/// </summary>
public static partial class PartTemplates
{
    /// <summary>Attribute names a derived part is read with when its template is not at hand (the units of SF-08).</summary>
    private static readonly (string Attribute, string Unit)[] KnownValues =
    [
        ("ratingA", "A"), ("resistance", "Ω"), ("capacitance", "F"), ("voltage", "V"), ("powerW", "W"),
    ];

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)?[pnumkMG]?$", RegexOptions.CultureInvariant)]
    private static partial Regex ValueRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhiteSpaceRegex();

    /// <summary>True when <paramref name="value"/> is a normalized value: a number with an optional p, n, u, m, k, M or G.</summary>
    public static bool IsValue(string? value) => value is not null && ValueRegex().IsMatch(value);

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

    /// <summary>The plain part of a symbol no template claims: one connector port with one pin per symbol pin (SF-03 step 2).</summary>
    public static Part Plain(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var part = new Part
        {
            Id = PartId.Parse($"local/{symbol.Id.Namespace}.{symbol.Id.Id}"),
            Manufacturer = "Local",
            Mpn = symbol.Id.Id,
            Description = symbol.DisplayName("en"),
            Category = symbol.Category ?? PartCategory.Generic,
            Ports = [new PortDef { Id = "P", Kind = PortKind.Connector, Pins = ValueList.From(symbol.Pins.Select(p => new PinDef { Id = p.Id })) }],
            SymbolMaps =
            [
                new SymbolMap
                {
                    Role = "symbol",
                    Symbol = symbol.Id,
                    PinMap = ValueDictionary.Create(symbol.Pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.Id, new LocalPinRef("P", p.Id)))),
                },
            ],
            Provenance = new Provenance("symbol"),
        };

        return part with { Completeness = PartValidator.Validate(part).Completeness };
    }

    /// <summary>
    /// Reads what the user typed as a value of <paramref name="template"/>: spaces and the template's unit are removed,
    /// <c>µ</c> becomes <c>u</c>. Empty text is accepted and means "no value" (<paramref name="value"/> is empty).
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

        var typed = text.Trim();
        if (typed.Length == 0)
        {
            return true;
        }

        var candidate = typed;
        if (template.Template.Unit is { Length: > 0 } unit)
        {
            if (candidate.EndsWith(unit, StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate[..^unit.Length];
            }
            else if (candidate.StartsWith(unit, StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate[unit.Length..];
            }
        }

        candidate = WhiteSpaceRegex().Replace(candidate, string.Empty).Replace('µ', 'u').Replace('μ', 'u');
        if (!IsValue(candidate))
        {
            error = $"'{typed}' is not a value. Use a number, optionally with p, n, u, m, k, M or G (4.7k).";
            return false;
        }

        value = candidate;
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

        var unit = template.Template.Unit;
        var slug = value.Replace("M", "mega", StringComparison.Ordinal).Replace("G", "giga", StringComparison.Ordinal).ToLowerInvariant();
        var attributes = template.Attributes.ToDictionary();
        attributes[attribute] = value;

        var ports = template.Ports;
        if (template.Template.PinRating && unit == "A" && char.IsDigit(value[^1]))
        {
            var rating = double.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            ports = ValueList.From(template.Ports.Select(port => port with { Pins = ValueList.From(port.Pins.Select(pin => pin with { MaxCurrentA = rating })) }));
        }

        return template with
        {
            Id = PartId.Parse($"{template.Id.Value}_{slug}"),
            Mpn = $"{template.Mpn}_{slug}",
            Description = $"{template.Description} {Display(value, unit)}".Trim(),
            Attributes = ValueDictionary.Create(attributes),
            Ports = ports,
            Template = null,
            DefaultFor = [], // a derived part is placed through its template, never claimed on its own
            DerivedFrom = template.Id,
            Provenance = new Provenance("template") { License = template.Provenance?.License },
            SourceLibrary = null,
        };
    }

    /// <summary>The value of a derived part as shown ("20 A", "4.7 kΩ"); empty when the part has none.</summary>
    public static string DisplayValue(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (part.DerivedFrom is null)
        {
            return string.Empty;
        }

        foreach (var (attribute, unit) in KnownValues)
        {
            if (part.Attributes.TryGetValue(attribute, out var value) && IsValue(value))
            {
                return Display(value, unit);
            }
        }

        return string.Empty;
    }

    /// <summary>The value of <paramref name="part"/> as shown, read with its <paramref name="template"/>'s attribute and unit.</summary>
    public static string DisplayValue(Part part, Part template)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(template);
        return template.Template?.ValueAttribute is { } attribute && part.Attributes.TryGetValue(attribute, out var value) && IsValue(value)
            ? Display(value, template.Template.Unit)
            : string.Empty;
    }

    /// <summary>Number, a space, prefix and unit; a unit-less value is shown as it is.</summary>
    private static string Display(string value, string? unit)
    {
        if (string.IsNullOrEmpty(unit))
        {
            return value;
        }

        var last = value[^1];
        var prefix = char.IsDigit(last) ? string.Empty : (last == 'u' ? "µ" : last.ToString());
        var number = char.IsDigit(last) ? value : value[..^1];
        return $"{number} {prefix}{unit}";
    }
}
