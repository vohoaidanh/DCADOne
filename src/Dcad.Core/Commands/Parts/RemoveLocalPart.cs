// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>Removes a part from the project's own parts (CMD-LOCALPART); refused while anything in the project uses it -
/// a device (naming up to five tags), a housing, terminal, seal, wire type or cable.</summary>
public sealed record RemoveLocalPart(PartId Id) : DocumentCommand
{
    public override string Description => $"Remove part {Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Id}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        if (!document.LocalParts.ContainsKey(Id))
        {
            return CommandErrors.NotFound("Part", Id);
        }

        var users = document.Devices.Values.Where(d => DeviceParts.Uses(d, Id)).Select(d => d.Tag).Order(StringComparer.Ordinal).ToList();
        if (users.Count > 0)
        {
            var tags = string.Join(", ", users.Take(5)) + (users.Count > 5 ? ", …" : string.Empty);
            return CommandResult.Failure("PART_IN_USE", $"{Id} is used by {users.Count} device(s): {tags}.", $"part:{Id}");
        }

        // Housings, terminals, seals, wire types and cables use parts too; removing one of those would only see it embedded
        // again (UsedParts.Embed runs after every command) or leave the reference dangling.
        if (UsedParts.Referenced(document).Contains(Id))
        {
            return CommandResult.Failure("PART_IN_USE", $"{Id} is used by the project's harness parts, wires or cables.", $"part:{Id}");
        }

        return CommandResult.Success(document with { LocalParts = document.LocalParts.Remove(Id) });
    }
}
