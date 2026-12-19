// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>Cascading edits shared by several commands.</summary>
internal static class DocumentEdits
{
    /// <summary>Removes wires with their drawings, detaches labels and frees cable cores.</summary>
    public static ProjectDocument RemoveWires(ProjectDocument document, IReadOnlySet<WireId> wires)
    {
        if (wires.Count == 0)
        {
            return document;
        }

        return document with
        {
            Wires = document.Wires.RemoveRange(wires),
            Sheets = document.Sheets.UpdateAll(sheet => sheet with
            {
                WireGraphics = sheet.WireGraphics.RemoveWhere(g => wires.Contains(g.Value.WireId)),
                Labels = sheet.Labels.UpdateAll(l => l.AttachedWireId is { } w && wires.Contains(w) ? l with { AttachedWireId = null } : l),
            }),
            Cables = document.Cables.UpdateAll(c => c with { Cores = c.Cores.RemoveWhere(core => wires.Contains(core.Value)) }),
        };
    }

    /// <summary>
    /// Moves what is on some pins of device <paramref name="from"/> to device <paramref name="to"/> (pin p becomes
    /// <c>map[p]</c>): wire ends, bus members, cable shields - and, between two devices, pin notes and I/O assignments.
    /// On one device (a rebind of a drawing) notes and I/O assignments stay: they describe the hardware channel, not the
    /// drawing. A receiver's own note or I/O assignment is never overwritten: notes are joined; an I/O assignment that
    /// would land on a pin that already has one stays on the source pin, so nothing is lost silently.
    /// Shared by joining, binding and splitting so they cannot drift apart; callers refuse <see cref="SplitsBusMember"/> first.
    /// </summary>
    public static ProjectDocument MovePins(ProjectDocument document, DeviceId from, DeviceId to, IReadOnlyDictionary<LocalPinRef, LocalPinRef> map)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(map);
        if (map.Count == 0)
        {
            return document;
        }

        PinRef Follow(PinRef pin) => pin.Device == from && map.TryGetValue(pin.Local, out var t) ? new PinRef(to, t.Port, t.Pin) : pin;
        var devices = document.Devices;
        if (from != to)
        {
            var source = document.Devices[from];
            var receiver = document.Devices[to];
            var notes = receiver.PinNotes;
            foreach (var (pin, note) in source.PinNotes.Where(n => map.ContainsKey(n.Key)))
            {
                notes = notes.SetItem(map[pin], notes.TryGetValue(map[pin], out var own) && own.Length > 0 ? $"{own}; {note}" : note);
            }

            devices = devices
                .SetItem(from, source with { PinNotes = ValueDictionary.Create(source.PinNotes.Where(n => !map.ContainsKey(n.Key))) })
                .SetItem(to, receiver with { PinNotes = notes });
        }

        return document with
        {
            Devices = devices,
            Wires = document.Wires.UpdateAll(w => w with { A = Follow(w.A), B = Follow(w.B) }),
            Networks = document.Networks.UpdateAll(n => n with
            {
                Members = ValueList.From(n.Members.Select(m => m.Device == from && map.TryGetValue(m.High, out var high)
                    ? new BusMember(to, high, m.Low is { } low ? map.GetValueOrDefault(low, low) : null)
                    : m)),
            }),
            Cables = document.Cables.UpdateAll(c => c with
            {
                ShieldA = c.ShieldA is { } a ? Follow(a) : null,
                ShieldB = c.ShieldB is { } b ? Follow(b) : null,
            }),
        };
    }

    /// <summary>
    /// True when moving <paramref name="map"/>'s pins to another device would tear a bus member apart: one of its pins
    /// moves and the other stays (a member names one device).
    /// </summary>
    public static bool SplitsBusMember(ProjectDocument document, DeviceId from, DeviceId to, IReadOnlyDictionary<LocalPinRef, LocalPinRef> map)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(map);
        return from != to && document.Networks.Values.SelectMany(n => n.Members)
            .Any(m => m.Device == from && m.Low is { } low && map.ContainsKey(m.High) != map.ContainsKey(low));
    }

    /// <summary>Removes symbols and every wire drawing anchored to them.</summary>
    public static Sheet RemoveSymbols(Sheet sheet, IReadOnlySet<SymbolInstanceId> symbols) =>
        sheet with
        {
            Symbols = sheet.Symbols.RemoveRange(symbols),
            WireGraphics = sheet.WireGraphics.RemoveWhere(g => Anchors(g.Value).Any(a => symbols.Contains(a.Symbol))),
        };

    /// <summary>
    /// CR-50: the symbol no longer draws <paramref name="functions"/>: a box loses them (and the wire drawings to <paramref name="pins"/>),
    /// a symbol left with none goes.
    /// </summary>
    public static Sheet RemoveFunctions(Sheet sheet, SymbolInstanceId symbol, IReadOnlyCollection<string> functions, IReadOnlySet<LocalPinRef>? pins = null)
    {
        var drawn = sheet.Symbols[symbol];
        if (!drawn.Functions.Any(functions.Contains))
        {
            return sheet;
        }

        var left = drawn.Box.RemoveAll(f => functions.Contains(f.Id));
        return left.Count == 0
            ? RemoveSymbols(sheet, new HashSet<SymbolInstanceId> { symbol })
            : sheet with
            {
                Symbols = sheet.Symbols.SetItem(symbol, drawn with { Box = left }),
                WireGraphics = pins is null ? sheet.WireGraphics : sheet.WireGraphics.RemoveWhere(g => Anchors(g.Value).Any(a => a.Symbol == symbol && pins.Contains(a.Pin))),
            };
    }

    /// <summary>Removes the drawings of <paramref name="wire"/> that are anchored to <paramref name="pin"/>.</summary>
    public static ProjectDocument RemoveGraphicsAtPin(ProjectDocument document, WireId wire, PinRef pin) =>
        document with
        {
            Sheets = document.Sheets.UpdateAll(sheet => sheet with
            {
                WireGraphics = sheet.WireGraphics.RemoveWhere(g =>
                    g.Value.WireId == wire
                    && Anchors(g.Value).Any(a =>
                        sheet.Symbols.TryGetValue(a.Symbol, out var symbol)
                        && symbol.DeviceId == pin.Device
                        && a.Pin == pin.Local)),
            }),
        };

    /// <summary>Removes segments and their use in forced wire routes.</summary>
    public static ProjectDocument RemoveSegmentsFromRoutes(ProjectDocument document, IReadOnlySet<SegmentId> segments) =>
        segments.Count == 0
            ? document
            : document with
            {
                Wires = document.Wires.UpdateAll(w => w with { RouteViaSegments = w.RouteViaSegments.RemoveAll(segments.Contains) }),
            };

    public static ProjectDocument UpdateConnectors(ProjectDocument document, Func<HarnessConnector, HarnessConnector> update) =>
        document with
        {
            Devices = document.Devices.UpdateAll(d => d with { HarnessConnectors = d.HarnessConnectors.UpdateAll(update) }),
        };

    /// <summary>Ensures one harness connector per port of <paramref name="part"/> and none for missing ports.</summary>
    public static Device SyncHarnessConnectors(Device device, Part part)
    {
        var connectors = device.HarnessConnectors.RemoveWhere(c => part.FindPort(c.Key) is null);
        foreach (var port in part.ConnectionPoints.Where(p => !connectors.ContainsKey(p.Id)))
        {
            connectors = connectors.Add(port.Id, new HarnessConnector
            {
                PortId = port.Id,
                Tag = HarnessConnector.DefaultTag(device.Tag, port.Id),
                HousingPartId = port.MatingPartIds.Count > 0 ? port.MatingPartIds[0] : null,
            });
        }

        return device with { HarnessConnectors = connectors };
    }

    /// <summary>
    /// ADR 0023 §3: a device with no part has one harness connector per port of its functions (a splice's P, an inline
    /// connector's M and F); a device with a part is left as it is.
    /// </summary>
    public static Device SyncOwnConnectors(ProjectDocument document, IPartCatalog catalog, Device device) =>
        device.Parts.Count == 0 && DeviceParts.TryBody(document, catalog, device, out var body) ? SyncHarnessConnectors(device, body) : device;

    /// <summary>Renames connector tags that still follow the default pattern of <paramref name="oldTag"/>.</summary>
    public static Device RetagConnectors(Device device, string oldTag) =>
        device with
        {
            HarnessConnectors = device.HarnessConnectors.UpdateAll(c =>
                c.Tag == HarnessConnector.DefaultTag(oldTag, c.PortId) ? c with { Tag = HarnessConnector.DefaultTag(device.Tag, c.PortId) } : c),
        };

    public static IEnumerable<PinGraphicAnchor> Anchors(WireGraphic graphic) =>
        new[] { graphic.Start, graphic.End }.OfType<PinGraphicAnchor>();
}
