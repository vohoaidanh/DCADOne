// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §4: which pins a device has, what each one is and how they are linked inside it - those of its main part, or,
/// for a device with no part, those of its functions (<see cref="DeviceParts.TryBody"/>). Read a device's pins only here -
/// <see cref="PartPins"/> is for a part on its own (a library preview, the part editor).
/// </summary>
public static class DevicePins
{
    /// <summary>The device's pins in its part's order (its functions' for a device with no part); empty when its part cannot be found.</summary>
    public static IReadOnlyList<LocalPinRef> Of(ProjectDocument document, IPartCatalog catalog, Device device) =>
        DeviceParts.TryBody(document, catalog, device, out var part) ? Of(device, part) : [];

    /// <summary>The pins of <paramref name="device"/> when its body (<see cref="DeviceParts.TryBody"/>), <paramref name="part"/>, is already at hand.</summary>
    public static IReadOnlyList<LocalPinRef> Of(Device device, Part part)
    {
        ArgumentNullException.ThrowIfNull(device);
        return [.. PartPins.Enumerate(part)];
    }

    /// <summary>True when the device's pins may have changed between two snapshots (another part, other functions).</summary>
    public static bool MayDiffer(Device before, Device after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return !DeviceParts.SameParts(before, after) || (after.Parts.Count == 0 && !before.Functions.Equals(after.Functions));
    }

    public static bool Has(ProjectDocument document, IPartCatalog catalog, Device device, LocalPinRef pin) =>
        DeviceParts.TryBody(document, catalog, device, out var part) && Has(device, part, pin);

    public static bool Has(Device device, Part part, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(device);
        return PartPins.Contains(part, pin);
    }

    /// <summary>
    /// The links inside the device (ADR 0023 §4, §8): the links its blocks give through their points (a coil's A1-A2, a
    /// contact's 11-14, every connection of a ground point shorted) and the part's own bridges.
    /// </summary>
    public static IEnumerable<InternalLink> Links(ProjectDocument document, IPartCatalog catalog, Device device) =>
        DeviceParts.TryBody(document, catalog, device, out var part) ? Links(document, catalog, device, part) : [];

    /// <summary><see cref="Links(ProjectDocument, IPartCatalog, Device)"/> when the device's body (<see cref="DeviceParts.TryBody"/>), <paramref name="part"/>, is at hand.</summary>
    public static IEnumerable<InternalLink> Links(ProjectDocument document, IPartCatalog catalog, Device device, Part part)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(part);
        var blocks = PartFunctions.Links(PartFunctions.Of(document, catalog, part), PartFunctions.BlockLookup(document, catalog));
        // A part written before its blocks gave the links may still list them: each link once.
        return blocks.Concat(part.InternalLinks).DistinctBy(Key);
    }

    private static (string, string, InternalLinkKind) Key(InternalLink link)
    {
        var (a, b) = (link.A.ToString(), link.B.ToString());
        return string.CompareOrdinal(a, b) <= 0 ? (a, b, link.Kind) : (b, a, link.Kind);
    }
}
