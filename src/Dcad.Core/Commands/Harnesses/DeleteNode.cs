// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Deletes a node, the segments touching it, their use in routes, and connector placements on it.</summary>
public sealed record DeleteNode(TopologyId TopologyId, NodeId NodeId) : DocumentCommand
{
    public override string Description => "Delete node";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Topologies.TryGetValue(TopologyId, out var topology))
        {
            return CommandErrors.NotFound("Topology", TopologyId);
        }

        if (!topology.Nodes.ContainsKey(NodeId))
        {
            return CommandErrors.NotFound("Node", NodeId);
        }

        var segments = topology.Segments.Values.Where(s => s.NodeA == NodeId || s.NodeB == NodeId).Select(s => s.Id).ToHashSet();
        var updated = topology with { Nodes = topology.Nodes.Remove(NodeId), Segments = topology.Segments.RemoveRange(segments) };
        var result = document with { Topologies = document.Topologies.SetItem(TopologyId, updated) };
        result = DocumentEdits.RemoveSegmentsFromRoutes(result, segments);
        result = DocumentEdits.UpdateConnectors(result, c => c.NodeId == NodeId ? c with { NodeId = null } : c);
        return CommandResult.Success(result);
    }
}
