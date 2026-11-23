// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Engine.Electrical;

/// <summary>CR-31: how a controller channel stands - what the I/O list, its tooltip and DRC (ELEC003, ELEC004) say alike.</summary>
public enum IoStatus
{
    /// <summary>No wire and no assignment.</summary>
    Free,

    /// <summary>Used, and nothing found wrong (a load whose current is not known is not checked).</summary>
    Ok,

    /// <summary>The load draws more than the channel gives.</summary>
    OverRating,

    /// <summary>The configured kind is one the channel cannot be set to.</summary>
    KindNotSupported,
}

/// <summary>One channel of a controller in the I/O list (ADR 0015).</summary>
/// <param name="Kind">The configured kind, else the channel's own.</param>
/// <param name="Signal">The assignment's signal, else the net's.</param>
/// <param name="Load">The assignment's load device, else the one the wiring reaches (<paramref name="LoadFromWiring"/>).</param>
/// <param name="LoadCurrentA">The assignment's current, else the load part's rated current; null = not known.</param>
public sealed record IoRow(
    DeviceId Device,
    string DeviceTag,
    LocalPinRef Pin,
    string PinName,
    IoChannel Channel,
    IoKind Kind,
    bool IsAssigned,
    string Signal,
    DeviceId? Load,
    string LoadTag,
    bool LoadFromWiring,
    double? LoadCurrentA,
    bool LoadCurrentGiven,
    double? RatingA,
    string Notes,
    ValueList<WireId> Wires,
    IoStatus Status);

/// <summary>
/// CR-31: the I/O list - every channel of every controller (a device whose part has I/O channels), in tag then pin order.
/// The one place a channel's load, current and status are found; tables, reports and DRC read them here.
/// </summary>
public static class IoList
{
    /// <summary>The standard attribute of a load's current (CR-19, stored in amperes).</summary>
    public const string RatedCurrentKey = "ratedCurrent";

    /// <summary>The devices whose part has I/O channels, by tag.</summary>
    public static IReadOnlyList<Device> Controllers(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return [.. document.Devices.Values
            .Where(d => PartResolver.TryResolve(document, catalog, d.PartId, out var part) && HasChannels(part))
            .OrderBy(d => d.Tag, Reports.NaturalOrder.Instance)];
    }

    /// <summary>Whether <paramref name="part"/> has an I/O channel.</summary>
    public static bool HasChannels(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Ports.Any(p => p.Pins.Any(pin => pin.Io is not null));
    }

    public static IReadOnlyList<IoRow> Build(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var nets = DerivedModel.For(document, catalog).Nets;
        var wiresByPin = WiresByPin(document);
        var rows = new List<IoRow>();
        foreach (var device in Controllers(document, catalog))
        {
            PartResolver.TryResolve(document, catalog, device.PartId, out var part);
            foreach (var port in part!.Ports)
            {
                foreach (var pin in port.Pins.Where(p => p.Io is not null))
                {
                    rows.Add(Row(document, catalog, nets, wiresByPin, device, new LocalPinRef(port.Id, pin.Id), pin));
                }
            }
        }

        return rows;
    }

    private static IoRow Row(
        ProjectDocument document, IPartCatalog catalog, Connectivity.NetSet nets, Dictionary<PinRef, List<WireId>> wiresByPin,
        Device device, LocalPinRef local, PinDef pin)
    {
        var channel = pin.Io!;
        var reference = new PinRef(device.Id, local.Port, local.Pin);
        device.IoAssignments.TryGetValue(local, out var assignment);
        var wires = wiresByPin.TryGetValue(reference, out var found) ? ValueList.From(found) : ValueList<WireId>.Empty;
        var net = nets.TryGetByPin(reference);
        var kind = assignment?.ConfiguredKind ?? channel.Kind;
        var signal = assignment is { SignalName.Length: > 0 } ? assignment.SignalName : wires.Count > 0 && net is not null ? net.SignalName : string.Empty;
        var load = assignment?.LoadDeviceId is { } given && document.Devices.ContainsKey(given) ? given
            : IsOutput(kind) ? LoadByWiring(document, net, device.Id) : null;
        var fromWiring = assignment?.LoadDeviceId is null && load is not null;
        var current = assignment?.LoadCurrentA ?? (load is { } l ? RatedCurrent(document, catalog, document.Devices[l]) : null);
        var status = wires.Count == 0 && assignment is null ? IoStatus.Free
            : !channel.Supports(kind) ? IoStatus.KindNotSupported
            : current is { } draw && channel.MaxCurrentA is { } max && draw > max ? IoStatus.OverRating
            : IoStatus.Ok;
        return new IoRow(
            device.Id, device.Tag, local, pin.Name, channel, kind, assignment is not null, signal,
            load, load is { } id ? document.Devices[id].Tag : string.Empty, fromWiring,
            current, assignment?.LoadCurrentA is not null, channel.MaxCurrentA, assignment?.Notes ?? string.Empty, wires, status);
    }

    /// <summary>Whether a channel of <paramref name="kind"/> drives a load (an output or a sensor supply): only those are
    /// given a load from the wiring - the far end of an input or a supply pin is not its load.</summary>
    public static bool IsOutput(IoKind kind) =>
        kind is IoKind.HighSideOut or IoKind.LowSideOut or IoKind.HalfBridgeOut or IoKind.PwmOut or IoKind.SensorSupply;

    /// <summary>The device a channel drives: the first (by tag) other device on its net, past splices, ground points and
    /// inline connectors; null when the net reaches none.</summary>
    public static DeviceId? LoadByWiring(ProjectDocument document, Connectivity.Net? net, DeviceId controller)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (net is null)
        {
            return null;
        }

        return net.Members
            .Select(m => m.Device)
            .Where(d => d != controller && document.Devices.ContainsKey(d))
            .Select(d => document.Devices[d])
            .Where(d => d.PartId != BuiltInParts.Splice && d.PartId != BuiltInParts.GroundPoint && d.PartId != BuiltInParts.InlineConnector)
            .OrderBy(d => d.Tag, Reports.NaturalOrder.Instance)
            .Select(d => (DeviceId?)d.Id)
            .FirstOrDefault();
    }

    /// <summary>A load's current from its part (<see cref="RatedCurrentKey"/>, the first of "12/24" values); null when it
    /// says none.</summary>
    public static double? RatedCurrent(ProjectDocument document, IPartCatalog catalog, Device load)
    {
        ArgumentNullException.ThrowIfNull(load);
        if (!PartResolver.TryResolve(document, catalog, load.PartId, out var part)
            || !(part.Attributes.TryGetValue(RatedCurrentKey, out var text) || part.Attributes.TryGetValue("RatedCurrentA", out text)))
        {
            return null;
        }

        return double.TryParse(text.Split('/')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var amps) ? amps : null;
    }

    internal static Dictionary<PinRef, List<WireId>> WiresByPin(ProjectDocument document)
    {
        var byPin = new Dictionary<PinRef, List<WireId>>();
        foreach (var wire in document.Wires.Values.OrderBy(w => w.Number, Reports.NaturalOrder.Instance))
        {
            foreach (var end in new[] { wire.A, wire.B })
            {
                if (!byPin.TryGetValue(end, out var list))
                {
                    byPin[end] = list = [];
                }

                list.Add(wire.Id);
            }
        }

        return byPin;
    }
}
