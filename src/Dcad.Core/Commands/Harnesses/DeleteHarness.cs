// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Deletes a harness and its topology; all references to it are cleared.</summary>
public sealed record DeleteHarness(HarnessId HarnessId) : DocumentCommand
{
    public override string Description => "Delete harness";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Harnesses.TryGetValue(HarnessId, out var harness))
        {
            return CommandErrors.NotFound("Harness", HarnessId);
        }

        var segments = document.Topologies.TryGetValue(harness.TopologyId, out var topology)
            ? topology.Segments.Keys.ToHashSet()
            : [];
        var result = DocumentEdits.RemoveSegmentsFromRoutes(document, segments);
        result = DocumentEdits.UpdateConnectors(result, c => c.HarnessId == HarnessId ? c with { HarnessId = null, NodeId = null } : c);
        result = result with
        {
            Harnesses = result.Harnesses.Remove(HarnessId),
            Topologies = result.Topologies.Remove(harness.TopologyId),
            Wires = result.Wires.UpdateAll(w => w.HarnessId == HarnessId ? w with { HarnessId = null } : w),
            Cables = result.Cables.UpdateAll(c => c.HarnessId == HarnessId ? c with { HarnessId = null } : c),
            Locations = result.Locations.UpdateAll(l => l.HarnessId == HarnessId ? l with { HarnessId = null } : l),
        };
        return CommandResult.Success(result);
    }
}
