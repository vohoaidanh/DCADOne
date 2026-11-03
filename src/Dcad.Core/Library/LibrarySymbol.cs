// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// A drawing shared by many parts (ADR 0018): it knows nothing about them. A part says which of its pins each
/// symbol pin is through a <see cref="SymbolMap"/>.
/// </summary>
public sealed record LibrarySymbol
{
    public required SymbolRef Id { get; init; }

    public string Description { get; init; } = string.Empty;

    public ValueList<Primitive> Graphics { get; init; } = [];

    public ValueList<LibrarySymbolPin> Pins { get; init; } = [];

    public ValueList<SymbolAnchor> Anchors { get; init; } = [];

    /// <summary>Incremented on every saved change (update detection, ADR 0012).</summary>
    public int Revision { get; init; } = 1;

    /// <summary>Library the symbol was copied from (project-embedded copies only).</summary>
    public string? SourceLibrary { get; init; }
}
