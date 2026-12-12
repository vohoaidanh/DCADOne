// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Engine.Electrical;

/// <summary>One pin of a controller in its pinout.</summary>
/// <param name="ChannelName">Its channel's name, with the point when the channel has several (<c>CAN1.H</c>); empty for a pin
/// in no channel.</param>
/// <param name="Kind">The configured kind of its channel; null for a pin in no channel.</param>
/// <param name="Wires">The numbers of its wires, joined.</param>
/// <param name="GoesTo">Where its wires go (TAG.PORT.PIN), joined.</param>
/// <param name="CsaMm2">The CSA of its first wire; null when unwired.</param>
/// <param name="Pages">The pages that draw the pin, joined.</param>
public sealed record PinoutRow(
    DeviceId Device,
    LocalPinRef Pin,
    string Name,
    PinRole Function,
    string ChannelName,
    IoKind? Kind,
    string Signal,
    string Wires,
    string GoesTo,
    double? CsaMm2,
    string Colour,
    string Pages,
    bool IsWired);

/// <summary>CR-31: the ECU pinout - every pin of one device in its part's order, with its channel, wires and where they go.</summary>
public static class Pinout
{
    public static IReadOnlyList<PinoutRow> Build(ProjectDocument document, IPartCatalog catalog, DeviceId deviceId)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!document.Devices.TryGetValue(deviceId, out var device) || !DeviceParts.TryBody(document, catalog, device, out var part))
        {
            return [];
        }

        var nets = DerivedModel.For(document, catalog).Nets;
        var wiresByPin = IoList.WiresByPin(document);
        var pages = PagesByPin(document, catalog, part, device);
        string Tag(DeviceId id) => document.Devices.TryGetValue(id, out var other) ? other.Tag : "?";
        var channels = new Dictionary<LocalPinRef, (DeviceChannel Channel, string Point)>();
        foreach (var channel in DeviceIo.Of(document, catalog, device))
        {
            foreach (var (point, pin) in channel.Points)
            {
                channels[pin] = (channel, point);
            }
        }

        var rows = new List<PinoutRow>();
        foreach (var local in DevicePins.Of(device, part))
        {
            var pin = PartPins.FindPinDef(part, local);
            var reference = new PinRef(device.Id, local.Port, local.Pin);
            var wires = wiresByPin.TryGetValue(reference, out var found) ? found.Select(id => document.Wires[id]).ToList() : [];
            var held = channels.TryGetValue(local, out var found2) ? found2 : default;
            var signal = held.Channel is { Signal.Length: > 0 } ? held.Channel.Signal
                : wires.Count > 0 && nets.TryGetByPin(reference) is { } net ? net.SignalName : string.Empty;
            var far = wires.Select(w => w.A == reference ? w.B : w.A).Select(p => $"{Tag(p.Device)}.{p.Port}.{p.Pin}");
            rows.Add(new PinoutRow(
                device.Id,
                local,
                pin?.Name ?? string.Empty,
                pin?.Role ?? PinRole.Signal,
                held.Channel is { } c ? (c.Points.Count > 1 ? $"{c.Name}.{held.Point}" : c.Name) : string.Empty,
                held.Channel?.Kind,
                signal,
                string.Join(", ", wires.Select(w => w.Number)),
                string.Join(", ", far),
                wires.Count > 0 ? wires[0].CsaMm2 : null,
                wires.Count > 0 ? wires[0].Color : string.Empty,
                pages.TryGetValue(local, out var on) ? string.Join(", ", on) : string.Empty,
                wires.Count > 0));
        }

        return rows;
    }

    // The page numbers whose symbols of the device draw each pin.
    private static Dictionary<LocalPinRef, SortedSet<int>> PagesByPin(ProjectDocument document, IPartCatalog catalog, Part part, Device device)
    {
        var pages = new Dictionary<LocalPinRef, SortedSet<int>>();
        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var symbol in sheet.Symbols.Values.Where(s => s.DeviceId == device.Id))
            {
                foreach (var pin in SymbolResolver.ShownPins(document, catalog, part, device, symbol))
                {
                    if (!pages.TryGetValue(pin, out var set))
                    {
                        pages[pin] = set = [];
                    }

                    set.Add(sheet.Number);
                }
            }
        }

        return pages;
    }
}
