// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>What assigning one part to several devices does: the changes made, and the devices left for Change part.</summary>
/// <param name="Changes">One part change per device that takes the part as it is drawn and wired.</param>
/// <param name="NeedChangePart">The tags of the devices that would lose a drawn piece or a wire - Change part (one device, its pieces
/// and pins paired by hand) is for them.</param>
public sealed record PartAssignmentPlan(IReadOnlyList<ChangeDevicePart> Changes, IReadOnlyList<string> NeedChangePart);

/// <summary>
/// CR-37 b: *Assign part…* on several devices at once (the devices drawn from symbols first, EPLAN's part assignment). Each device is
/// matched as Change part matches it (its rule <see cref="Fits"/>, then Engine <see cref="PartMatch"/>: pieces by function, pins through
/// them); a device whose drawn pieces all find room and whose wired pins all stay takes the part, the others are named and left alone.
/// Nothing is split, deleted or dropped.
/// </summary>
public static class PartAssignment
{
    public static PartAssignmentPlan Plan(ProjectDocument document, IPartCatalog catalog, IEnumerable<DeviceId> devices, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(part);
        var changes = new List<ChangeDevicePart>();
        var left = new List<string>();
        foreach (var id in devices.Distinct())
        {
            if (!document.Devices.TryGetValue(id, out var device) || DeviceParts.Uses(device, part.Id))
            {
                continue;
            }

            if (!Fits(document, catalog, device, part))
            {
                left.Add(device.Tag);
                continue;
            }

            var match = PartMatch.Suggest(document, catalog, id, part);
            if (match.Unmatched.Count > 0 || ChangeDevicePart.WiresOnDroppedPins(document, id, match.PinMap).Count > 0)
            {
                left.Add(device.Tag);
                continue;
            }

            changes.Add(new ChangeDevicePart(id, part.Id, match.PinMap) { RoleMap = match.RoleMap });
        }

        return new PartAssignmentPlan(changes, left);
    }

    /// <summary>
    /// Change part's rule (MD-07, P7): at least as many pins, and a function of the same block for every piece the device has placed. A
    /// device with no part (ADR 0023 §3) takes any part with a function of the same block (or one that allows it) for each piece -
    /// its functions are what it is.
    /// </summary>
    public static bool Fits(ProjectDocument document, IPartCatalog catalog, Device device, Part part)
    {
        ArgumentNullException.ThrowIfNull(device);
        return DeviceParts.TryBody(document, catalog, device, out var old)
            && Fits(document, catalog, device, old, FunctionPlacements.Of(document, catalog, device.Id), part);
    }

    /// <summary>The same rule, given the device's part now and its pieces (Change part has them read once).</summary>
    public static bool Fits(ProjectDocument document, IPartCatalog catalog, Device device, Part oldPart, IReadOnlyList<FunctionPlacement> pieces, Part part)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(oldPart);
        ArgumentNullException.ThrowIfNull(part);
        var roles = FunctionPlacements.RolesOf(document, catalog, part);
        if (DeviceParts.IsBody(oldPart))
        {
            return PartMatch.Suggest(document, catalog, device.Id, part).Unmatched.Count == 0;
        }

        // P7: every placed function finds one of its block in the part (or one that allows it), with pins to spare; the product
        // group does not decide (EPLAN: a part is what its functions are).
        return DevicePins.Of(device, part).Count >= DevicePins.Of(device, oldPart).Count
            && FunctionPlacements.CanHold(pieces, roles);
    }

    /// <summary>Makes the plan as one step named <paramref name="description"/>; null when done (or nothing to do), else why not.</summary>
    public static string? Apply(DocumentStore store, PartAssignmentPlan plan, string description)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Changes.Count == 0)
        {
            return null;
        }

        var result = store.Execute(plan.Changes.Count == 1 ? plan.Changes[0] : new Transaction(description, [.. plan.Changes]));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }
}
