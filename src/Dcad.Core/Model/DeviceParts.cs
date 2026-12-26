// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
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

    /// <summary>
    /// ADR 0023 §3: what the device is made of as one part - its main part, or, for a device with no part, a part made of its
    /// own functions (their points as pins, in the blocks' point order; their values; never stored). False when a listed part
    /// cannot be found. Read pins, links and functions of any device through it.
    /// </summary>
    public static bool TryBody(ProjectDocument document, IPartCatalog catalog, Device device, [NotNullWhen(true)] out Part? body)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(device);
        if (device.Parts.Count > 0)
        {
            return TryMain(document, catalog, device, out body);
        }

        if (!Bodies.TryGetValue(device, out var cached) || !ReferenceEquals(cached.Types, document.LocalFunctionTypes)
            || !ReferenceEquals(cached.Revision, catalog.Revision))
        {
            cached = new BodyEntry(document.LocalFunctionTypes, catalog.Revision, MakeBody(document, device, PartFunctions.BlockLookup(document, catalog), catalog));
            Bodies.AddOrUpdate(device, cached);
        }

        body = cached.Body;
        return true;
    }

    /// <summary>
    /// True for a device that has no part yet (ADR 0023 §3: drawn symbol first, or a temporary device) - what SF-07 marks
    /// "no real part". A splice, a ground point and an inline connector have no part by nature and are not counted.
    /// </summary>
    public static bool LacksPart(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.Parts.Count == 0 && !ConnectionDevices.Is(device);
    }

    /// <summary>
    /// CR-54: what wires land on at the device - its main part's first port; for a device with no part what the engineer said,
    /// else what its first function's type says. Null when nothing is known of it (a part that cannot be found, no function).
    /// </summary>
    public static PortKind? ConnectionOf(ProjectDocument document, IPartCatalog catalog, Device device) =>
        TryBody(document, catalog, device, out var body) && body.ConnectionPoints.Count > 0 ? body.ConnectionPoints[0].Kind : null;

    /// <summary>True for the part <see cref="TryBody"/> makes of a device with no part (never a real part).</summary>
    public static bool IsBody(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Id.Manufacturer == BodyNamespace && part.Manufacturer.Length == 0;
    }

    private const string BodyNamespace = "device";

    private static readonly ConditionalWeakTable<Device, BodyEntry> Bodies = new();

    private sealed record BodyEntry(object Types, object Revision, Part Body);

    private static Part MakeBody(ProjectDocument document, Device device, Func<FunctionTypeId, FunctionDefinition?> find, IPartCatalog catalog)
    {
        var ports = new List<(string Port, List<string> Pins, PortKind Kind)>();
        var functions = new List<PartFunction>();
        foreach (var (id, function) in device.Functions)
        {
            var order = find(function.Type)?.Points.ToList() ?? [];
            foreach (var pin in function.Points.OrderBy(p => order.IndexOf(p.Key) is var i and >= 0 ? i : int.MaxValue).Select(p => p.Value))
            {
                var port = ports.FirstOrDefault(p => p.Port == pin.Port);
                if (port.Pins is null)
                {
                    port = (pin.Port, [], device.Connection ?? FunctionTypes.ConnectionOf(document, catalog, function.Type));
                    ports.Add(port);
                }

                if (!port.Pins.Contains(pin.Pin))
                {
                    port.Pins.Add(pin.Pin);
                }
            }

            functions.Add(new PartFunction { Id = id, Type = function.Type, Points = function.Points, Values = function.Values });
        }

        return new Part
        {
            Id = PartId.Parse($"{BodyNamespace}/{device.Id}"),
            Manufacturer = string.Empty,
            Mpn = string.Empty,
            Group = ConnectionDevices.Is(device) || device.Functions.Count == 0
                ? ConnectionDevices.GroupOf(device)
                : ProductGroups.StartingWith(catalog, device.Functions.Values.First().Type) ?? ProductGroupId.Generic,
            ConnectionPoints = [.. ports.Select(p => new PortDef { Id = p.Port, Kind = p.Kind, Pins = [.. p.Pins.Select(pin => new PinDef { Id = pin })] })],
            Functions = [.. functions],
        };
    }

    /// <summary>Every part the device lists, the main one first; empty when it has none.</summary>
    public static IReadOnlyList<PartId> All(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return [.. device.Parts.Select(p => p.PartId)];
    }

    /// <summary>P7: every part the device is made of with how many of it (a BOM's lines), the main one first.</summary>
    public static IReadOnlyList<DevicePart> Quantities(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.Parts;
    }

    /// <summary>P8: every part as text for Properties ("relay, socket × 2"); empty when the device has none.</summary>
    public static string ListText(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return string.Join(", ", device.Parts.Select(p => p.Quantity > 1 ? $"{p.PartId} × {p.Quantity.ToString(CultureInfo.InvariantCulture)}" : p.PartId.Value));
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
