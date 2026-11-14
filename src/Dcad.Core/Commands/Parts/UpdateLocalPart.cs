// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>
/// Replaces the project's copy of a part (CMD-LOCALPART). CR-11 pulls forward the case the Library Manager needs: the
/// simple fields change (MPN, maker, description, category, value, attributes) while the ports, pins, internal links
/// and symbol maps stay as they are, so no device needs re-pinning. A part whose pins, links or maps changed is
/// refused (<c>PART_PINS_CHANGED</c>) while the project uses it, until S6 adds the pin map; a part nothing uses changes
/// freely (CR-14).
/// </summary>
public sealed record UpdateLocalPart(Part Part) : DocumentCommand
{
    public override string Description => $"Update part {Part.Id}";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var subject = $"part:{Part.Id}";
        if (!document.LocalParts.TryGetValue(Part.Id, out var old))
        {
            return CommandErrors.NotFound("Part", Part.Id);
        }

        if (PartValidator.Validate(Part).Errors is { Count: > 0 } errors)
        {
            return CommandResult.Failure("PART_INVALID", errors[0].Message, subject);
        }

        // CR-14: a part nothing in the project uses yet may change its pins freely (no device to re-pin).
        if ((old.Ports != Part.Ports || old.InternalLinks != Part.InternalLinks || old.DynamicLinks != Part.DynamicLinks
            || old.SymbolMaps != Part.SymbolMaps) && UsedParts.Referenced(document).Contains(Part.Id))
        {
            return CommandResult.Failure(
                "PART_PINS_CHANGED",
                $"The pins, links or symbols of {Part.Id} changed; change them in the part editor.",
                subject);
        }

        return CommandResult.Success(document with { LocalParts = document.LocalParts.SetItem(Part.Id, Part) });
    }
}
