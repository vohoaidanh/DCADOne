// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Removes a location that no device uses.</summary>
public sealed record RemoveLocation(string Code) : DocumentCommand
{
    public override string Description => $"Remove location {Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Locations.ContainsKey(Code))
        {
            return CommandErrors.NotFound("Location", Code);
        }

        return document.Devices.Values.Any(d => d.Location == Code)
            ? CommandResult.Failure("LOCATION_IN_USE", $"Location '{Code}' is used by devices.", $"location:{Code}")
            : CommandResult.Success(document with { Locations = document.Locations.Remove(Code) });
    }
}
