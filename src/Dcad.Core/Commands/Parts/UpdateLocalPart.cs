// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>
/// Replaces the project's copy of a part (CMD-LOCALPART). CR-11 pulls forward the case the Library Manager needs: the
/// simple fields change (MPN, maker, description, category, value, attributes) while the ports, pins, internal links
/// and symbol maps stay as they are, so no device needs re-pinning. A part nothing uses changes freely (CR-14). A part
/// the project uses whose pins, links or maps changed needs <see cref="PinMap"/> (K-06, from <see cref="PartDiff"/>):
/// every device of the part is then re-pinned by it as <see cref="ChangeDevicePart"/> does - wires, notes, harness and
/// drawings follow, and a wire on a pin that goes refuses the update (nothing is dropped silently). Without it the
/// update is refused (<c>PART_PINS_CHANGED</c>).
/// </summary>
public sealed record UpdateLocalPart(Part Part) : DocumentCommand
{
    public override string Description => $"Update part {Part.Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Part.Id}"];

    /// <summary>Each old pin that stays, with its new pin (<see cref="PartDiff.PinMap"/>); null = the pins must not change
    /// while a device uses the part.</summary>
    public ValueDictionary<LocalPinRef, LocalPinRef>? PinMap { get; init; }

    /// <summary>LB-30 *Delete these wires*: the wires on pins <see cref="PinMap"/> drops are removed instead of refusing the update.</summary>
    public bool DropWires { get; init; }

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
        // The lists compare by content: an editor may build an equal list again.
        var pinsChanged = !old.ConnectionPoints.Equals(Part.ConnectionPoints) || !old.InternalLinks.Equals(Part.InternalLinks)
            || !old.Functions.Equals(Part.Functions);
        if (pinsChanged && PinMap is null && UsedParts.Referenced(document).Contains(Part.Id))
        {
            return CommandResult.Failure(
                "PART_PINS_CHANGED",
                $"The pins, links or symbols of {Part.Id} changed; change them in the part editor.",
                subject);
        }

        var result = document with { LocalParts = document.LocalParts.SetItem(Part.Id, Part) };
        if (!pinsChanged || PinMap is null)
        {
            return CommandResult.Success(result);
        }

        // K-06: every device of the part re-pinned by the map, as a part change to the same part does.
        foreach (var device in result.Devices.Values.Where(d => DeviceParts.Uses(d, Part.Id)).OrderBy(d => d.Id).ToList())
        {
            // A harness cavity or a function's own data (an ECU channel's signal) on a pin that goes is data, as a wire is:
            // never dropped silently.
            var lost = device.HarnessConnectors.Values.SelectMany(c => c.Cavities.Keys.Select(pin => new LocalPinRef(c.PortId, pin)))
                .Concat(device.Functions.Values.Where(f => f.HasOwnData).SelectMany(f => f.Points.Values)).FirstOrDefault(pin => !PinMap.ContainsKey(pin));
            if (lost != default && !DropWires)
            {
                return CommandResult.Failure("PART_PIN_IN_USE", $"Pin {lost} of {device.Tag} holds a cavity or a function's own data; map it to a pin of the new part.", $"device:{device.Id}");
            }

            var repinned = new ChangeDevicePart(device.Id, Part.Id, PinMap, RemoveWiresOnDroppedPins: DropWires).Execute(result, context);
            if (!repinned.Succeeded)
            {
                return repinned;
            }

            result = repinned.Document;
        }

        return CommandResult.Success(result);
    }
}
