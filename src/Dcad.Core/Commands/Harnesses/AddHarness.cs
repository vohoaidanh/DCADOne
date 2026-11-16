// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Harnesses;

/// <summary>Adds a harness together with its (empty) topology.</summary>
public sealed record AddHarness(Harness Harness) : DocumentCommand
{
    public override string Description => $"Add harness {Harness.Tag}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Harness.Tag}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Harnesses.ContainsKey(Harness.Id))
        {
            return CommandErrors.AlreadyExists("Harness", Harness.Id);
        }

        if (document.Topologies.ContainsKey(Harness.TopologyId))
        {
            return CommandErrors.AlreadyExists("Topology", Harness.TopologyId);
        }

        return CommandResult.Success(document with
        {
            Harnesses = document.Harnesses.Add(Harness.Id, Harness),
            Topologies = document.Topologies.Add(Harness.TopologyId, new Topology { Id = Harness.TopologyId }),
        });
    }
}
