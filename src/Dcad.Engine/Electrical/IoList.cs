// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Engine.Electrical;

/// <summary>CR-31: how a controller channel stands - what the I/O list, its tooltip and DRC (ELEC003) say alike.</summary>
public enum IoStatus
{
    /// <summary>No wire and nothing set in the project.</summary>
    Free,

    /// <summary>Used, and nothing found wrong (a load whose current is not known is not checked).</summary>
    Ok,

    /// <summary>The load draws more than the channel gives.</summary>
    OverRating,
}

/// <summary>One channel of a controller in the I/O list (ADR 0015; a channel is an I/O function, ADR 0023 §8).</summary>
/// <param name="Function">The device function that is the channel.</param>
/// <param name="Pins">Its pins in the device's pin order; the first names the row.</param>
/// <param name="Kind">The configured kind (the function's block).</param>
/// <param name="Signal">The channel's signal, else the net's.</param>
/// <param name="Load">The channel's load device, else the one the wiring reaches (<paramref name="LoadFromWiring"/>).</param>
/// <param name="LoadCurrentA">The channel's load current, else the load part's rated current; null = not known.</param>
public sealed record IoRow(
    DeviceId Device,
    string DeviceTag,
    string Function,
    ValueList<LocalPinRef> Pins,
    string PinName,
    DeviceChannel Channel,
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
    IoStatus Status)
{
    /// <summary>The pin that names the row (the channel's first).</summary>
    public LocalPinRef Pin => Pins.Count > 0 ? Pins[0] : default;

    /// <summary>The channel's pins as PORT.PIN, joined.</summary>
    public string PinText => string.Join(", ", Pins.Select(p => $"{p.Port}.{p.Pin}"));
}

/// <summary>
/// CR-31: the I/O list - every channel of every controller (a device with I/O functions, <see cref="DeviceIo"/>), in tag
/// then pin order. The one place a channel's load, current and status are found; tables, reports and DRC read them here.
/// </summary>
public static class IoList
{
    /// <summary>The standard attribute of a load's current (CR-19, stored in amperes).</summary>
    public const string RatedCurrentKey = "ratedCurrent";

    /// <summary>The devices with I/O channels, by tag.</summary>
    public static IReadOnlyList<Device> Controllers(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return [.. document.Devices.Values
            .Where(d => DeviceIo.HasChannels(document, catalog, d))
            .OrderBy(d => d.Tag, Reports.NaturalOrder.Instance)];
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
            DeviceParts.TryBody(document, catalog, device, out var body);
            foreach (var channel in DeviceIo.Of(document, catalog, device))
            {
                rows.Add(Row(document, catalog, nets, wiresByPin, device, body, channel));
            }
        }

        return rows;
    }

    private static IoRow Row(
        ProjectDocument document, IPartCatalog catalog, Connectivity.NetSet nets, Dictionary<PinRef, List<WireId>> wiresByPin,
        Device device, Part? body, DeviceChannel channel)
    {
        var references = channel.Pins.Select(p => new PinRef(device.Id, p.Port, p.Pin)).ToList();
        var wires = ValueList.From(references.SelectMany(r => wiresByPin.TryGetValue(r, out var found) ? found : []).Distinct());
        var net = references.Select(nets.TryGetByPin).FirstOrDefault(n => n is not null);
        var signal = channel.Signal.Length > 0 ? channel.Signal : wires.Count > 0 && net is not null ? net.SignalName : string.Empty;
        var load = channel.Load is { } given && document.Devices.ContainsKey(given) ? given
            : IsOutput(channel.Kind) ? LoadByWiring(document, net, device.Id) : null;
        var fromWiring = channel.Load is null && load is not null;
        var current = channel.LoadCurrentA ?? (load is { } l ? RatedCurrent(document, catalog, document.Devices[l]) : null);
        var status = wires.Count == 0 && !channel.IsAssigned ? IoStatus.Free
            : current is { } draw && channel.MaxCurrentA is { } max && draw > max ? IoStatus.OverRating
            : IoStatus.Ok;
        var pinName = body is not null && channel.Pins.Count > 0 ? PartPins.FindPinDef(body, channel.Pins[0])?.Name ?? string.Empty : string.Empty;
        return new IoRow(
            device.Id, device.Tag, channel.Function, channel.Pins, pinName, channel, channel.Kind, channel.IsAssigned, signal,
            load, load is { } id ? document.Devices[id].Tag : string.Empty, fromWiring,
            current, channel.LoadCurrentA is not null, channel.MaxCurrentA, channel.Notes, wires, status);
    }

    /// <summary>Whether a channel of <paramref name="kind"/> drives a load (an output or a sensor supply): only those are
    /// given a load from the wiring - the far end of an input or a supply pin is not its load.</summary>
    public static bool IsOutput(IoKind kind) =>
        kind is IoKind.HighSideOut or IoKind.LowSideOut or IoKind.HalfBridgeOut or IoKind.PwmOut or IoKind.AnalogOut or IoKind.SensorSupply;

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
            .Where(d => !ConnectionDevices.Is(d))
            .OrderBy(d => d.Tag, Reports.NaturalOrder.Instance)
            .Select(d => (DeviceId?)d.Id)
            .FirstOrDefault();
    }

    /// <summary>A load's current as DeviceProperties reads it - its own, else its part's (<see cref="RatedCurrentKey"/>, the first of "12/24" values); null when it
    /// says none.</summary>
    public static double? RatedCurrent(ProjectDocument document, IPartCatalog catalog, Device load)
    {
        ArgumentNullException.ThrowIfNull(load);
        if ((DeviceProperties.StoredOf(document, catalog, load, RatedCurrentKey) ?? DeviceProperties.StoredOf(document, catalog, load, "RatedCurrentA")) is not { } text)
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
