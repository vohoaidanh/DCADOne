// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Devices;

/// <summary>
/// Gives a device another part (CMD-CHGPART). <paramref name="PinMap"/> names the new pin of each old pin that stays;
/// everything that refers to one follows it. A wire on a pin that goes is never deleted silently: the command is
/// rejected unless <paramref name="RemoveWiresOnDroppedPins"/> confirms it (<see cref="WiresOnDroppedPins"/> lists them).
/// </summary>
public sealed record ChangeDevicePart(
    DeviceId DeviceId,
    PartId PartId,
    ValueDictionary<LocalPinRef, LocalPinRef> PinMap,
    bool RemoveWiresOnDroppedPins = false) : DocumentCommand
{
    public override string Description => "Change part";

    /// <summary>The wires of the device that have an end on a pin <paramref name="pinMap"/> does not keep.</summary>
    public static IReadOnlyList<WireId> WiresOnDroppedPins(ProjectDocument document, DeviceId deviceId, ValueDictionary<LocalPinRef, LocalPinRef> pinMap)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(pinMap);
        bool Dropped(PinRef pin) => pin.Device == deviceId && !pinMap.ContainsKey(pin.Local);
        return document.Wires.Values.Where(w => Dropped(w.A) || Dropped(w.B)).Select(w => w.Id).ToList();
    }

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(PinMap);
        if (!document.Devices.TryGetValue(DeviceId, out var device))
        {
            return CommandErrors.NotFound("Device", DeviceId);
        }

        var subject = $"device:{DeviceId}";
        if (!PartResolver.TryResolve(document, context.Parts, PartId, out var part))
        {
            return CommandErrors.NotFound("Part", PartId);
        }

        if (PinMap.Values.Distinct().Count() != PinMap.Count)
        {
            return CommandResult.Failure("CHANGE_PART_PIN_TWICE", "Two pins are mapped to the same new pin.", subject);
        }

        var dynamicPins = DynamicPins(device, part);
        foreach (var unknown in PinMap.Values.Where(p => !PartPins.Contains(part, p, dynamicPins)))
        {
            return CommandResult.Failure("CHANGE_PART_PIN_MISSING", $"The new part has no pin '{unknown}'.", subject);
        }

        if (ConnectorsWithNoPlace(device, part).FirstOrDefault(c => c.Ext.Count > 0) is { } holdsData)
        {
            return CommandResult.Failure("CHANGE_PART_CONNECTOR_DATA_LOST", $"Connector '{holdsData.Tag}' holds plugin data; map one of its pins to keep it.", subject);
        }

        var dropped = WiresOnDroppedPins(document, DeviceId, PinMap);
        if (dropped.Count > 0 && !RemoveWiresOnDroppedPins)
        {
            return CommandResult.Failure("CHANGE_PART_WIRES_ON_DROPPED_PINS", $"{dropped.Count} wire(s) are on pins the new part does not keep.", subject);
        }

        var changed = device with
        {
            PartId = PartId,
            DynamicPinCount = dynamicPins,
            PinNotes = ValueDictionary.Create(device.PinNotes.Where(n => PinMap.ContainsKey(n.Key))
                .Select(n => new KeyValuePair<LocalPinRef, string>(PinMap[n.Key], n.Value))),
            IoAssignments = ValueDictionary.Create(device.IoAssignments.Where(a => PinMap.ContainsKey(a.Key))
                .Select(a => new KeyValuePair<LocalPinRef, IoAssignment>(PinMap[a.Key], a.Value with { Pin = PinMap[a.Key] }))),
        };
        var result = DocumentEdits.RemoveWires(document, dropped.ToHashSet());
        result = result with
        {
            Devices = result.Devices.SetItem(DeviceId, FollowConnectors(changed, part)),
            Wires = result.Wires.UpdateAll(w => w with { A = Follow(w.A), B = Follow(w.B) }),
            Networks = result.Networks.UpdateAll(n => n with { Members = ValueList.From(n.Members.SelectMany(FollowMember)) }),
            Cables = result.Cables.UpdateAll(c => c with { ShieldA = FollowShield(c.ShieldA), ShieldB = FollowShield(c.ShieldB) }),
        };
        return CommandResult.Success(result with
        {
            Sheets = result.Sheets.UpdateAll(sheet => FollowSheet(sheet, result, context.Parts, part)),
        });
    }

    /// <summary>A dynamic port of the new part has at least the pins mapped onto it; a part without one has no count.</summary>
    private int DynamicPins(Device device, Part part)
    {
        if (!part.Ports.Any(p => p.IsDynamic))
        {
            return 0;
        }

        var mapped = PinMap.Values.Where(p => part.FindPort(p.Port) is { IsDynamic: true })
            .Select(p => int.TryParse(p.Pin, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ? index : 0);
        return Math.Max(device.DynamicPinCount, mapped.DefaultIfEmpty().Max());
    }

    /// <summary>
    /// A connector stays on its port if the new part has it, else moves to the port its pins go to, with its harness,
    /// node, tag and plugin data; a housing mated the old port, so a moved one takes the new port's. Cavities follow their pins.
    /// </summary>
    private Device FollowConnectors(Device device, Part part)
    {
        var connectors = ValueDictionary<string, HarnessConnector>.Empty;
        foreach (var (connector, port) in ConnectorPlaces(device, part).Where(c => c.Port is not null))
        {
            connectors = connectors.Add(port!, port == connector.PortId ? connector : MoveConnector(connector, port!, device.Tag, part));
        }

        var cavities = device.HarnessConnectors.Values
            .SelectMany(c => c.Cavities.Select(a => (Pin: new LocalPinRef(c.PortId, a.Key), a.Value)))
            .Where(a => PinMap.ContainsKey(a.Pin))
            .Select(a => (Pin: PinMap[a.Pin], a.Value))
            .ToList();
        var synced = DocumentEdits.SyncHarnessConnectors(device with { HarnessConnectors = connectors }, part);
        return synced with
        {
            HarnessConnectors = synced.HarnessConnectors.UpdateAll(c => c with
            {
                Cavities = ValueDictionary.Create(cavities.Where(a => a.Pin.Port == c.PortId).Select(a => new KeyValuePair<string, CavityAssignment>(a.Pin.Pin, a.Value))),
            }),
        };
    }

    /// <summary>Each connector with the port it ends on; null when the new part has no place for it. Connectors keeping their port choose first.</summary>
    private IEnumerable<(HarnessConnector Connector, string? Port)> ConnectorPlaces(Device device, Part part)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var connector in device.HarnessConnectors.Values.OrderBy(c => part.FindPort(c.PortId) is null))
        {
            var port = part.FindPort(connector.PortId) is not null
                ? connector.PortId
                : PinMap.Where(m => m.Key.Port == connector.PortId).Select(m => m.Value.Port).FirstOrDefault();
            yield return (connector, port is not null && taken.Add(port) ? port : null);
        }
    }

    private IEnumerable<HarnessConnector> ConnectorsWithNoPlace(Device device, Part part) =>
        ConnectorPlaces(device, part).Where(c => c.Port is null).Select(c => c.Connector);

    private static HarnessConnector MoveConnector(HarnessConnector connector, string port, string deviceTag, Part part) =>
        connector with
        {
            PortId = port,
            Tag = connector.Tag == HarnessConnector.DefaultTag(deviceTag, connector.PortId) ? HarnessConnector.DefaultTag(deviceTag, port) : connector.Tag,
            HousingPartId = part.FindPort(port) is { MatingPartIds.Count: > 0 } target ? target.MatingPartIds[0] : null,
        };

    private PinRef Follow(PinRef pin) =>
        pin.Device == DeviceId && PinMap.TryGetValue(pin.Local, out var kept) ? new PinRef(DeviceId, kept.Port, kept.Pin) : pin;

    private PinRef? FollowShield(PinRef? pin) =>
        pin is not { } value || value.Device != DeviceId ? pin : PinMap.ContainsKey(value.Local) ? Follow(value) : null;

    /// <summary>A member loses its low pin if that goes, and leaves the network if its high pin goes.</summary>
    private IEnumerable<BusMember> FollowMember(BusMember member)
    {
        if (member.Device != DeviceId)
        {
            return [member];
        }

        return PinMap.TryGetValue(member.High, out var high)
            ? [member with { High = high, Low = member.Low is { } low && PinMap.TryGetValue(low, out var kept) ? kept : null }]
            : [];
    }

    private Sheet FollowSheet(Sheet sheet, ProjectDocument document, IPartCatalog catalog, Part part)
    {
        var ours = sheet.Symbols.Values.Where(s => s.DeviceId == DeviceId).Select(s => s.Id).ToHashSet();
        if (ours.Count == 0)
        {
            return sheet;
        }

        var graphics = sheet.WireGraphics.UpdateAll(g => g with { Start = Follow(g.Start, ours), End = Follow(g.End, ours) });
        var symbols = sheet.Symbols.UpdateAll(symbol => !ours.Contains(symbol.Id) ? symbol : FollowSymbol(symbol, graphics, document, catalog, part));
        return sheet with { Symbols = symbols, WireGraphics = graphics };
    }

    private GraphicAnchor Follow(GraphicAnchor anchor, HashSet<SymbolInstanceId> ours) =>
        anchor is PinGraphicAnchor pin && ours.Contains(pin.Symbol) && PinMap.TryGetValue(pin.Pin, out var kept) ? pin with { Pin = kept } : anchor;

    /// <summary>The role stays if the new part draws it with every pin a wire is drawn to; otherwise the generated symbol shows them all.</summary>
    private SymbolInstance FollowSymbol(SymbolInstance symbol, ValueDictionary<WireGraphicId, WireGraphic> graphics, ProjectDocument document, IPartCatalog catalog, Part part)
    {
        var drawnTo = graphics.Values.SelectMany(g => new[] { g.Start, g.End }).OfType<PinGraphicAnchor>().Where(a => a.Symbol == symbol.Id).Select(a => a.Pin).ToList();
        var definition = symbol.SymbolId is { } role ? SymbolResolver.Find(document, catalog, part, role) : null;
        var shown = definition is not null && drawnTo.All(pin => Draws(definition, pin)) ? definition : null;
        var subset = symbol.PinSubset.Where(PinMap.ContainsKey).Select(p => PinMap[p]).Where(p => shown is null || Draws(shown, p)).ToList();
        return symbol with
        {
            SymbolId = shown is null ? null : symbol.SymbolId,
            PinSubset = subset.Count > 0 && drawnTo.All(subset.Contains) ? ValueList.From(subset) : ValueList<LocalPinRef>.Empty,
        };
    }

    private static bool Draws(SymbolDef definition, LocalPinRef pin) => definition.PinAnchors.Any(a => a.Pin == pin);
}
