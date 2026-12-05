// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §4: which parts a device has. The one place outside the commands and the file mapping that reads
/// <see cref="Device.PartId"/>; step P5 turns it into a list of parts, possibly empty, without changing the callers.
/// </summary>
public static class DeviceParts
{
    /// <summary>The id of the device's main part; null when it has none (from P5 on).</summary>
    public static PartId? MainId(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.PartId;
    }

    /// <summary>The device's main part, from the project's copies, the catalog or the built-in parts.</summary>
    public static bool TryMain(ProjectDocument document, IPartCatalog catalog, Device device, [NotNullWhen(true)] out Part? part)
    {
        ArgumentNullException.ThrowIfNull(device);
        part = null;
        return MainId(device) is { } id && PartResolver.TryResolve(document, catalog, id, out part);
    }

    /// <summary>Every part the device lists, the main one first; empty when it has none (from P5 on).</summary>
    public static IReadOnlyList<PartId> All(Device device) => MainId(device) is { } id ? [id] : [];

    /// <summary>The main part's id as text for a list or a search; empty when the device has no part.</summary>
    public static string MainText(Device device) => MainId(device)?.Value ?? string.Empty;

    /// <summary>True when the device lists <paramref name="part"/> among its parts.</summary>
    public static bool Uses(Device device, PartId part) => All(device).Contains(part);

    /// <summary>
    /// A new device like <paramref name="source"/> (Duplicate): the same parts, description, location and parent, under a new id
    /// and tag; nothing of it is placed and no wire reaches it.
    /// </summary>
    public static Device NewLike(Device source, DeviceId id, string tag)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Device
        {
            Id = id,
            Tag = tag,
            PartId = source.PartId,
            Description = source.Description,
            Location = source.Location,
            ParentId = source.ParentId,
        };
    }

    /// <summary>True when both devices list the same parts (a part change between two snapshots).</summary>
    public static bool SameParts(Device before, Device after) => All(before).SequenceEqual(All(after));
}
