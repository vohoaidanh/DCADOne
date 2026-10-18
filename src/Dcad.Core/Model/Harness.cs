// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A harness: a filter over wires plus its topology (v1: one topology per harness).</summary>
public sealed record Harness
{
    public required HarnessId Id { get; init; }

    public required string Tag { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? PartNumber { get; init; }

    public required TopologyId TopologyId { get; init; }

    public string? VariantExpr { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
