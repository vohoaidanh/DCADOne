// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Adds a cable; wires listed in its cores are linked to it (and removed from any other cable).</summary>
public sealed record AddCable(Cable Cable) : DocumentCommand
{
    public override string Description => $"Add cable {Cable.Tag}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Cable.Tag}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Cables.ContainsKey(Cable.Id))
        {
            return CommandErrors.AlreadyExists("Cable", Cable.Id);
        }

        var result = document with { Cables = document.Cables.Add(Cable.Id, Cable) };
        foreach (var (core, wire) in Cable.Cores)
        {
            result = CableCores.Link(result, Cable.Id, core, wire);
        }

        return CommandResult.Success(result);
    }
}
