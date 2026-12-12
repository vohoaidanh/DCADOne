// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §4: which parts a device has (<see cref="Device.Parts"/>, the main part first) and the functions a part gives it.
/// The one place outside the commands and the file mapping that reads <see cref="Device.Parts"/>.
/// </summary>
public static class DeviceParts
{
    /// <summary>The id of the device's main part; null when it has none.</summary>
    public static PartId? MainId(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.Parts.Count > 0 ? device.Parts[0].PartId : null;
    }

    /// <summary>The device's main part, from the project's copies, the catalog or the built-in parts.</summary>
    public static bool TryMain(ProjectDocument document, IPartCatalog catalog, Device device, [NotNullWhen(true)] out Part? part)
    {
        ArgumentNullException.ThrowIfNull(device);
        part = null;
        return MainId(device) is { } id && PartResolver.TryResolve(document, catalog, id, out part);
    }

    /// <summary>Every part the device lists, the main one first; empty when it has none.</summary>
    public static IReadOnlyList<PartId> All(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return [.. device.Parts.Select(p => p.PartId)];
    }

    /// <summary>The main part's id as text for a list or a search; empty when the device has no part.</summary>
    public static string MainText(Device device) => MainId(device)?.Value ?? string.Empty;

    /// <summary>True when the device lists <paramref name="part"/> among its parts.</summary>
    public static bool Uses(Device device, PartId part) => All(device).Contains(part);

    /// <summary>The parts list of a device made of <paramref name="part"/> alone.</summary>
    public static ValueList<DevicePart> Only(PartId part) => [new DevicePart(part)];

    /// <summary>
    /// ADR 0023 §3: the functions a device made of <paramref name="part"/> has - one per function template
    /// (<see cref="PartFunctions.Of(ProjectDocument, IPartCatalog, Part)"/>), under the template's id and with its type and pins.
    /// </summary>
    public static ValueDictionary<string, DeviceFunction> FunctionsOf(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return ValueDictionary.Create(PartFunctions.Of(document, catalog, part).Select(f => new KeyValuePair<string, DeviceFunction>(
            f.Id, new DeviceFunction { Type = f.Type, Points = f.Points, PartFunction = f.Id })));
    }

    /// <summary>
    /// <paramref name="device"/> made of <paramref name="part"/> alone, with the part's functions (its own values and the
    /// rest kept): what adding the device or giving it a part writes.
    /// </summary>
    public static Device WithMain(ProjectDocument document, IPartCatalog catalog, Device device, Part part)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(part);
        var main = MainId(device) == part.Id ? device.Parts[0] : new DevicePart(part.Id);
        return device with { Parts = [main, .. device.Parts.Skip(1).Where(p => p.PartId != part.Id)], Functions = FunctionsOf(document, catalog, part) };
    }

    /// <summary>
    /// A new device like <paramref name="source"/> (Duplicate): the same parts, functions, values, description, location and
    /// parent, under a new id and tag; nothing of it is placed and no wire reaches it.
    /// </summary>
    public static Device NewLike(Device source, DeviceId id, string tag)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Device
        {
            Id = id,
            Tag = tag,
            Parts = source.Parts,
            Functions = source.Functions,
            Values = source.Values,
            Description = source.Description,
            Location = source.Location,
            ParentId = source.ParentId,
        };
    }

    /// <summary>True when both devices list the same parts (a part change between two snapshots).</summary>
    public static bool SameParts(Device before, Device after) => All(before).SequenceEqual(All(after));
}
