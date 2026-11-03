// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// Finds what a role of a part draws (REP-03, ADR 0018): the part's own symbol, else its map onto a library symbol,
/// else the category default; the generator is the caller's last step.
/// Everything below sees only a <see cref="SymbolDef"/>; where the drawing came from stays here.
/// </summary>
public static class SymbolResolver
{
    /// <summary>A library symbol: the project's embedded copy first, then the catalog.</summary>
    public static bool TryResolveLibrary(ProjectDocument document, IPartCatalog catalog, SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return document.LocalSymbols.TryGetValue(id, out symbol) || catalog.TryGetSymbol(id, out symbol);
    }

    /// <summary>The drawing of <paramref name="role"/>, or null when the part has no such role or its map cannot be applied.</summary>
    public static SymbolDef? Find(ProjectDocument document, IPartCatalog catalog, Part part, string role)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (part.FindSymbol(role) is { } own)
        {
            return own;
        }

        return Maps(document, catalog, part).FirstOrDefault(m => m.Role == role) is { } map && TryResolveLibrary(document, catalog, map.Symbol, out var symbol)
            ? Apply(symbol, map, part)
            : null;
    }

    /// <summary>The roles of a part that can be drawn, own symbols first, each once.</summary>
    public static IReadOnlyList<string> Roles(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Symbols.Select(s => s.Id)
            .Concat(Maps(document, catalog, part).Where(m => Find(document, catalog, part, m.Role) is not null).Select(m => m.Role))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// The maps a part draws through: its own, or when it has no symbol at all the category defaults. These take the
    /// part's pins in order, role after role, and apply only when the pin counts are equal.
    /// </summary>
    public static IReadOnlyList<SymbolMap> Maps(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(part);
        if (part.SymbolMaps.Count > 0)
        {
            return part.SymbolMaps;
        }

        if (part.Symbols.Count > 0 || !document.Settings.Drawing.DefaultSymbols.TryGetValue(part.Category, out var defaults))
        {
            return [];
        }

        var pins = PartPins.Enumerate(part, 0).ToList();
        var maps = new List<SymbolMap>(defaults.Count);
        var used = 0;
        foreach (var entry in defaults)
        {
            if (!TryResolveLibrary(document, catalog, entry.Symbol, out var symbol) || used + symbol.Pins.Count > pins.Count)
            {
                return [];
            }

            var pinMap = symbol.Pins.Select((p, i) => new KeyValuePair<string, LocalPinRef>(p.Id, pins[used + i]));
            maps.Add(new SymbolMap { Role = entry.Role, Symbol = entry.Symbol, PinMap = ValueDictionary.Create(pinMap) });
            used += symbol.Pins.Count;
        }

        return used == pins.Count ? maps : [];
    }

    /// <summary>
    /// The library symbols the drawings of a part depend on, whether or not they resolve now: a change to one can change
    /// what <see cref="Maps"/> gives even when what it gives afterwards no longer names that symbol.
    /// </summary>
    public static IEnumerable<SymbolRef> References(ProjectDocument document, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(part);
        if (part.SymbolMaps.Count > 0)
        {
            return part.SymbolMaps.Select(m => m.Symbol);
        }

        return part.Symbols.Count == 0 && document.Settings.Drawing.DefaultSymbols.TryGetValue(part.Category, out var defaults)
            ? defaults.Select(d => d.Symbol)
            : [];
    }

    /// <summary>The symbol in the part's own pin names; null when the map misses one of the symbol's pins.</summary>
    private static SymbolDef? Apply(LibrarySymbol symbol, SymbolMap map, Part part)
    {
        var anchors = new List<SymbolPinAnchor>(symbol.Pins.Count);
        foreach (var pin in symbol.Pins)
        {
            if (!map.PinMap.TryGetValue(pin.Id, out var partPin))
            {
                return null;
            }

            anchors.Add(new SymbolPinAnchor(partPin, pin.Position, pin.Outward));
        }

        return new SymbolDef
        {
            Id = map.Role,
            Graphics = symbol.Graphics,
            PinAnchors = ValueList.From(anchors),
            Anchors = symbol.Anchors,

            // A symbol's pins are fixed, while a dynamic port has as many pins as each device says.
            IsPartial = part.Ports.Any(p => p.IsDynamic) || PartPins.Enumerate(part, 0).Any(p => !anchors.Exists(a => a.Pin == p)),
        };
    }
}
