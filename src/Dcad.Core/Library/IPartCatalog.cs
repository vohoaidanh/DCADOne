// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;

namespace Dcad.Core.Library;

/// <summary>Looks up library parts and symbols by id.</summary>
public interface IPartCatalog
{
    /// <summary>All parts the catalog offers (the Parts tab lists them).</summary>
    IEnumerable<Part> Parts { get; }

    /// <summary>All symbols the catalog offers (the Symbols tab lists them).</summary>
    IEnumerable<LibrarySymbol> Symbols { get; }

    bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part);

    bool TryGetSymbol(SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol);

    /// <summary>
    /// An object that is replaced whenever the content changes. Caches of derived data compare it by reference, never
    /// the catalog itself: a live catalog (<see cref="LivePartCatalog"/>) stays one object while its content is swapped.
    /// A catalog that never changes is its own revision.
    /// </summary>
    object Revision => this;

    /// <summary>
    /// CR-19: the attribute definitions of the libraries the catalog holds (names, quantities); none by default. A part's own
    /// definitions and <see cref="StandardAttributes"/> fill in for a key no library defines.
    /// </summary>
    IReadOnlyList<AttributeDef> AttributeDefs => [];

    /// <summary>ADR 0023: the function types of the libraries the catalog holds; none by default (Core's built-in ones are
    /// always found through <see cref="FunctionTypes"/>).</summary>
    IReadOnlyList<FunctionDefinition> FunctionTypes => [];

    /// <summary>ADR 0023: the product groups of the libraries the catalog holds; none by default.</summary>
    IReadOnlyList<ProductGroup> ProductGroups => [];

    /// <summary>CR-40: what each library says about the groups symbols are listed in, the highest-priority one first; read it
    /// only through <see cref="SymbolGroups"/>.</summary>
    IReadOnlyList<SymbolGroupLayer> SymbolGroupLayers => [];
}
