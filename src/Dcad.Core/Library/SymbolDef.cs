// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A graphical symbol of a part. A part may have several (relay coil / contacts).</summary>
public sealed record SymbolDef
{
    public required string Id { get; init; }

    public ValueList<Primitive> Graphics { get; init; } = [];

    public ValueList<SymbolPinAnchor> PinAnchors { get; init; } = [];

    /// <summary>Where the texts that go with the symbol are placed (ADR 0018).</summary>
    public ValueList<SymbolAnchor> Anchors { get; init; } = [];

    /// <summary>True when the symbol shows only some pins of the part.</summary>
    public bool IsPartial { get; init; }
}
