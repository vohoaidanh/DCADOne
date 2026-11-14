// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>Removes a part from the project's own parts (CMD-LOCALPART); refused while a device uses it, naming up to five
/// of their tags.</summary>
public sealed record RemoveLocalPart(PartId Id) : DocumentCommand
{
    public override string Description => $"Remove part {Id}";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        if (!document.LocalParts.ContainsKey(Id))
        {
            return CommandErrors.NotFound("Part", Id);
        }

        var users = document.Devices.Values.Where(d => d.PartId == Id).Select(d => d.Tag).Order(StringComparer.Ordinal).ToList();
        if (users.Count > 0)
        {
            var tags = string.Join(", ", users.Take(5)) + (users.Count > 5 ? ", …" : string.Empty);
            return CommandResult.Failure("PART_IN_USE", $"{Id} is used by {users.Count} device(s): {tags}.", $"part:{Id}");
        }

        return CommandResult.Success(document with { LocalParts = document.LocalParts.Remove(Id) });
    }
}
