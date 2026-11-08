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
}
