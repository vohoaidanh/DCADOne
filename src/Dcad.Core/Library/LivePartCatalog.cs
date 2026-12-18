// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;

namespace Dcad.Core.Library;

/// <summary>
/// One catalog object for the app's life whose content is swapped when the libraries reload (LB-02, CORE-F5). Every
/// read goes to the current content, which is never changed in place; <see cref="Revision"/> is that content, so a
/// cache built before a swap is seen as stale.
/// </summary>
public sealed class LivePartCatalog(IPartCatalog initial) : IPartCatalog
{
    private IPartCatalog _current = initial ?? throw new ArgumentNullException(nameof(initial));

    /// <summary>The current content.</summary>
    public IPartCatalog Current => Volatile.Read(ref _current);

    public IEnumerable<Part> Parts => Current.Parts;

    public IEnumerable<LibrarySymbol> Symbols => Current.Symbols;

    public object Revision => Current.Revision;

    public IReadOnlyList<AttributeDef> AttributeDefs => Current.AttributeDefs;

    public IReadOnlyList<FunctionDefinition> FunctionTypes => Current.FunctionTypes;

    public IReadOnlyList<ProductGroup> ProductGroups => Current.ProductGroups;

    public IReadOnlyList<SymbolGroupLayer> SymbolGroupLayers => Current.SymbolGroupLayers;

    public bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part) => Current.TryGetPart(id, out part);

    public bool TryGetSymbol(SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol) => Current.TryGetSymbol(id, out symbol);

    /// <summary>Replaces the content; readers see either the old or the new content, never a mix.</summary>
    public void Swap(IPartCatalog content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (ReferenceEquals(content, this))
        {
            throw new ArgumentException("A live catalog cannot hold itself.", nameof(content));
        }

        Volatile.Write(ref _current, content);
    }
}
