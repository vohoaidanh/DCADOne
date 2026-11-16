// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Project;

/// <summary>Renames a location code and updates every device using it (one undo step).</summary>
public sealed record RenameLocation(string OldCode, string NewCode) : DocumentCommand
{
    public override string Description => $"Rename location {OldCode} to {NewCode}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{OldCode}", $"{NewCode}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Locations.TryGetValue(OldCode, out var location))
        {
            return CommandErrors.NotFound("Location", OldCode);
        }

        if (OldCode == NewCode)
        {
            return CommandResult.Success(document);
        }

        if (document.Locations.ContainsKey(NewCode))
        {
            return CommandErrors.AlreadyExists("Location", NewCode);
        }

        return CommandResult.Success(document with
        {
            Locations = document.Locations.Remove(OldCode).Add(NewCode, location with { Code = NewCode }),
            Devices = document.Devices.UpdateAll(d => d.Location == OldCode ? d with { Location = NewCode } : d),
        });
    }
}
