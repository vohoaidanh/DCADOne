// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A part catalog backed by dictionaries.</summary>
public sealed class InMemoryPartCatalog : IPartCatalog
{
    private readonly ValueDictionary<PartId, Part> _parts;
    private readonly ValueDictionary<SymbolRef, LibrarySymbol> _symbols;

    /// <summary>Creates the catalog; throws on duplicate ids.</summary>
    public InMemoryPartCatalog(
        IEnumerable<Part> parts,
        IEnumerable<LibrarySymbol>? symbols = null,
        IEnumerable<AttributeDef>? attributeDefs = null,
        IEnumerable<FunctionDefinition>? functionTypes = null,
        IEnumerable<ProductGroup>? productGroups = null,
        IEnumerable<SymbolGroupLayer>? symbolGroups = null)
    {
        _parts = ValueDictionary.FromValues(parts, p => p.Id);
        _symbols = ValueDictionary.FromValues(symbols ?? [], s => s.Id);
        AttributeDefs = [.. attributeDefs ?? []];
        FunctionTypes = [.. functionTypes ?? []];
        ProductGroups = [.. productGroups ?? []];
        SymbolGroupLayers = [.. symbolGroups ?? []];
    }

    public IReadOnlyList<AttributeDef> AttributeDefs { get; }

    public IReadOnlyList<FunctionDefinition> FunctionTypes { get; }

    public IReadOnlyList<ProductGroup> ProductGroups { get; }

    public IReadOnlyList<SymbolGroupLayer> SymbolGroupLayers { get; }

    public static InMemoryPartCatalog Empty { get; } = new([]);

    public IEnumerable<Part> Parts => _parts.Values;

    public IEnumerable<LibrarySymbol> Symbols => _symbols.Values;

    public bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part) => _parts.TryGetValue(id, out part);

    public bool TryGetSymbol(SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol) => _symbols.TryGetValue(id, out symbol);
}
