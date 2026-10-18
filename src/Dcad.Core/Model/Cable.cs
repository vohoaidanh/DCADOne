// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A multi-core cable instance; each core is an ordinary <see cref="Wire"/> pointing back to it.</summary>
public sealed record Cable
{
    public required CableId Id { get; init; }

    public required string Tag { get; init; }

    public required PartId CablePartId { get; init; }

    /// <summary>Core id (from the cable part) to the wire using it.</summary>
    public ValueDictionary<string, WireId> Cores { get; init; } = ValueDictionary<string, WireId>.Empty;

    public PinRef? ShieldA { get; init; }

    public PinRef? ShieldB { get; init; }

    public HarnessId? HarnessId { get; init; }

    public string? VariantExpr { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
