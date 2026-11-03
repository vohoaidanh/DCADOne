// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// One role of a part drawn by a library symbol: which part pin each symbol pin is. It names every symbol pin
/// (ADR 0018).
/// </summary>
public sealed record SymbolMap
{
    /// <summary>The role placed by <see cref="Model.SymbolInstance.SymbolId"/> (<c>coil</c>, <c>contact</c>).</summary>
    public required string Role { get; init; }

    public required SymbolRef Symbol { get; init; }

    public ValueDictionary<string, LocalPinRef> PinMap { get; init; } = ValueDictionary<string, LocalPinRef>.Empty;
}
