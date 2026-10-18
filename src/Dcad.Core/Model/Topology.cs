// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>The graph of a harness: nodes and segments.</summary>
public sealed record Topology
{
    public required TopologyId Id { get; init; }

    public ValueDictionary<NodeId, TopologyNode> Nodes { get; init; } = ValueDictionary<NodeId, TopologyNode>.Empty;

    public ValueDictionary<SegmentId, Segment> Segments { get; init; } = ValueDictionary<SegmentId, Segment>.Empty;
}
