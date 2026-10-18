// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Deletes a segment and its use in forced wire routes.</summary>
public sealed record DeleteSegment(TopologyId TopologyId, SegmentId SegmentId) : DocumentCommand
{
    public override string Description => "Delete segment";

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

        var result = document with { Topologies = document.Topologies.SetItem(TopologyId, topology with { Segments = topology.Segments.Remove(SegmentId) }) };
        result = DocumentEdits.RemoveSegmentsFromRoutes(result, new HashSet<SegmentId> { SegmentId });
        return CommandResult.Success(result);
    }
}
