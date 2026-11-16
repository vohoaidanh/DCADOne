// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Adds a location.</summary>
public sealed record AddLocation(Location Location) : DocumentCommand
{
    public override string Description => $"Add location {Location.Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Location.Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Locations.ContainsKey(Location.Code)
            ? CommandErrors.AlreadyExists("Location", Location.Code)
            : CommandResult.Success(document with { Locations = document.Locations.Add(Location.Code, Location) });
    }
}
