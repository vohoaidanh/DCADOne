// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A bundle section between two nodes. <see cref="LengthMm"/> is the real length, independent of the drawing.</summary>
public sealed record Segment
{
    public required SegmentId Id { get; init; }

    public required NodeId NodeA { get; init; }

    public required NodeId NodeB { get; init; }

    public required double LengthMm { get; init; }

    public double? ToleranceMm { get; init; }

    public ValueList<Protection> Protections { get; init; } = [];

    /// <summary>Plugin extension data keyed by <c>pluginId.type</c>, values are compact JSON (ADR 0013).</summary>
    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;

    public bool Connects(NodeId a, NodeId b) => (NodeA == a && NodeB == b) || (NodeA == b && NodeB == a);
}
