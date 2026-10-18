// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Adds a segment between two nodes.</summary>
public sealed record AddSegment(TopologyId TopologyId, Segment Segment) : DocumentCommand
{
    public override string Description => "Add segment";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Topologies.TryGetValue(TopologyId, out var topology))
        {
            return CommandErrors.NotFound("Topology", TopologyId);
        }

        if (topology.Segments.ContainsKey(Segment.Id))
        {
            return CommandErrors.AlreadyExists("Segment", Segment.Id);
        }

        var result = document with { Topologies = document.Topologies.SetItem(TopologyId, topology with { Segments = topology.Segments.Add(Segment.Id, Segment) }) };
        return CommandResult.Success(result);
    }
}
