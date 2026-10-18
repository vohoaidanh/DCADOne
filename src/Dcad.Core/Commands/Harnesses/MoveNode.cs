// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Moves a node in the drawing (real segment lengths are not changed).</summary>
public sealed record MoveNode(TopologyId TopologyId, NodeId NodeId, Point2 Position) : DocumentCommand
{
    public override string Description => "Move node";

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

        var result = document with { Topologies = document.Topologies.SetItem(TopologyId, topology with { Nodes = topology.Nodes.Update(NodeId, n => n with { Position = Position }) }) };
        return CommandResult.Success(result);
    }
}
