// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Adds a node to a topology.</summary>
public sealed record AddNode(TopologyId TopologyId, TopologyNode Node) : DocumentCommand
{
    public override string Description => "Add node";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Topologies.TryGetValue(TopologyId, out var topology))
        {
            return CommandErrors.NotFound("Topology", TopologyId);
        }

        if (topology.Nodes.ContainsKey(Node.Id))
        {
            return CommandErrors.AlreadyExists("Node", Node.Id);
        }

        var result = document with { Topologies = document.Topologies.SetItem(TopologyId, topology with { Nodes = topology.Nodes.Add(Node.Id, Node) }) };
        return CommandResult.Success(result);
    }
}
