// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>Checks a library symbol, and the symbol maps of a part against the symbols they name (ADR 0018).</summary>
public static class SymbolValidator
{
    public static IReadOnlyList<ValidationError> Validate(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var subject = $"symbol:{symbol.Id}";
        var errors = new List<ValidationError>();
        if (symbol.Id == default)
        {
            errors.Add(new("SYMBOL_ID_EMPTY", "A library symbol needs an id.", subject));
        }

        if (symbol.Pins.Any(p => p.Id.Length == 0))
        {
            errors.Add(new("SYMBOL_PIN_ID_EMPTY", "A symbol pin needs an id.", subject));
        }

        foreach (var group in symbol.Pins.GroupBy(p => p.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("SYMBOL_PIN_DUPLICATE", $"Symbol pin '{group.Key}' is declared more than once.", subject));
        }

        foreach (var group in symbol.Anchors.GroupBy(a => a.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("SYMBOL_ANCHOR_DUPLICATE", $"Symbol anchor '{group.Key}' is declared more than once.", subject));
        }

        foreach (var language in symbol.Names.Keys.Where(k => !IsLanguageCode(k)))
        {
            errors.Add(new("SYMBOL_NAME_LANGUAGE_INVALID", $"'{language}' is not a language code (two lower-case letters, e.g. 'en').", subject));
        }

        if (symbol.Pins.Count > 0 && symbol.Pins.All(p => p.Optional))
        {
            errors.Add(new("SYMBOL_ALL_PINS_OPTIONAL", "A symbol needs at least one pin that is not optional.", subject));
        }

        foreach (var pin in symbol.Graphics.Select(g => g.Pin).OfType<string>().Distinct(StringComparer.Ordinal).Where(p => symbol.Pins.All(x => x.Id != p)))
        {
            errors.Add(new("SYMBOL_PRIMITIVE_PIN_UNKNOWN", $"A graphic belongs to pin '{pin}', which the symbol does not have.", subject));
        }

        if (symbol.Category is { Value.Length: 0 })
        {
            errors.Add(new("SYMBOL_CATEGORY_INVALID", "The symbol's category is empty.", subject));
        }

        return errors;
    }

    private static bool IsLanguageCode(string text) => text.Length == 2 && text.All(c => c is >= 'a' and <= 'z');

    /// <summary>Every map of <paramref name="part"/> must name a symbol <paramref name="find"/> knows, all its required pins and no others.</summary>
    public static IEnumerable<ValidationError> CheckMaps(Part part, Func<SymbolRef, LibrarySymbol?> find)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(find);
        var subject = $"part:{part.Id}";
        foreach (var map in part.SymbolMaps)
        {
            if (find(map.Symbol) is not { } symbol)
            {
                yield return new("PART_SYMBOL_MISSING", $"Role '{map.Role}' names unknown symbol '{map.Symbol}'.", subject);
                continue;
            }

            foreach (var pin in symbol.Pins.Where(p => !p.Optional && !map.PinMap.ContainsKey(p.Id)))
            {
                yield return new("PART_SYMBOL_MAP_INCOMPLETE", $"Role '{map.Role}' does not map pin '{pin.Id}' of symbol '{map.Symbol}'.", subject);
            }

            foreach (var key in map.PinMap.Keys.Where(k => symbol.Pins.All(p => p.Id != k)))
            {
                yield return new("PART_SYMBOL_MAP_UNKNOWN", $"Role '{map.Role}' maps pin '{key}', which symbol '{map.Symbol}' does not have.", subject);
            }
        }
    }
}
