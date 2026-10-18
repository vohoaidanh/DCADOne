// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;

namespace Dcad.Engine.Connectivity;

/// <summary>
/// A set of pins electrically connected by wires and <c>Short</c>-kind internal links
/// (docs/04-domain-model.md section 4, docs/06-harness-engine.md section 1). Derived, never persisted.
/// </summary>
public sealed record Net
{
    public required NetId Id { get; init; }

    /// <summary>Every pin in the equivalence class, sorted (includes unwired pins shorted to a wired one).</summary>
    public required ValueList<PinRef> Members { get; init; }

    /// <summary>Wires in this net, sorted. Never empty: a net always has at least one wire.</summary>
    public required ValueList<WireId> WireIds { get; init; }

    /// <summary>Resolved per docs/06-harness-engine.md section 1 step 4; never empty.</summary>
    public required string SignalName { get; init; }

    /// <summary>True when members disagree on an explicit <c>Wire.SignalName</c> (DRC <c>ELEC002</c>).</summary>
    public bool SignalConflict { get; init; }
}
