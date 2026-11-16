// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Replaces a location (name, harness rule).</summary>
public sealed record UpdateLocation(Location Location) : DocumentCommand
{
    public override string Description => $"Edit location {Location.Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Location.Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Locations.ContainsKey(Location.Code)
            ? CommandResult.Success(document with { Locations = document.Locations.SetItem(Location.Code, Location) })
            : CommandErrors.NotFound("Location", Location.Code);
    }
}
