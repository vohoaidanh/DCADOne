// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A node of a harness topology. <see cref="Position"/> is only the drawing position.</summary>
public sealed record TopologyNode
{
    public required NodeId Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public NodeKind Kind { get; init; }

    public Point2 Position { get; init; }

    /// <summary>Part used at this node (clip, grommet, label), if any.</summary>
    public PartId? PartId { get; init; }

    /// <summary>Plugin extension data keyed by <c>pluginId.type</c>, values are compact JSON (ADR 0013).</summary>
    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
