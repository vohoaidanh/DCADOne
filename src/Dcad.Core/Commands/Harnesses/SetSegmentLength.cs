// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Sets the real length of a segment.</summary>
public sealed record SetSegmentLength(TopologyId TopologyId, SegmentId SegmentId, double LengthMm) : DocumentCommand
{
    public override string Description => "Set segment length";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Topologies.TryGetValue(TopologyId, out var topology))
        {
            return CommandErrors.NotFound("Topology", TopologyId);
        }

        if (!topology.Segments.ContainsKey(SegmentId))
        {
            return CommandErrors.NotFound("Segment", SegmentId);
        }

        var result = document with { Topologies = document.Topologies.SetItem(TopologyId, topology with { Segments = topology.Segments.Update(SegmentId, s => s with { LengthMm = LengthMm }) }) };
        return CommandResult.Success(result);
    }
}
