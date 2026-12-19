// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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

    /// <summary>
    /// MD-10: the role a placed symbol of an old role draws on the new part (old role → new role). A role not named here
    /// keeps its name; it stays drawn when the new part draws that role with the pins its wires are drawn to.
    /// </summary>
    public ValueDictionary<string, string> RoleMap { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>
    /// MD-10: old roles the new part has no room for, each moved, with its symbols, the wires on its pins and their notes,
    /// to a new device of the old part (D-55: nothing is lost). The device must be new and use the old part.
    /// </summary>
    public ValueDictionary<string, Device> Split { get; init; } = ValueDictionary<string, Device>.Empty;

    /// <summary>MD-10: old roles whose placed symbols are deleted; wires on their pins go only as dropped pins do.</summary>
    public ValueList<string> RemoveRoles { get; init; } = [];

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

        if (Split.Count > 0 || RemoveRoles.Count > 0)
        {
            var separated = SeparateRoles(document, context, device, subject);
            if (!separated.Succeeded)
            {
                return separated;
            }

            document = separated.Document;
            device = document.Devices[DeviceId];
        }

        if (PinMap.Values.Distinct().Count() != PinMap.Count)
        {
            return CommandResult.Failure("CHANGE_PART_PIN_TWICE", "Two pins are mapped to the same new pin.", subject);
        }

        foreach (var unknown in PinMap.Values.Where(p => !PartPins.Contains(part, p)))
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

        var changed = DeviceParts.WithMain(document, context.Parts, device, part) with
        {
            PinNotes = ValueDictionary.Create(device.PinNotes.Where(n => PinMap.ContainsKey(n.Key))
                .Select(n => new KeyValuePair<LocalPinRef, string>(PinMap[n.Key], n.Value))),
        };
        changed = changed with { Functions = Carried(document, context.Parts, part, device, changed.Functions) };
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

    /// <summary>
    /// The role (renamed through <see cref="RoleMap"/>) stays if the new part draws it with every pin a wire is drawn to;
    /// otherwise the generated symbol shows them all.
    /// </summary>
    private SymbolInstance FollowSymbol(SymbolInstance symbol, ValueDictionary<WireGraphicId, WireGraphic> graphics, ProjectDocument document, IPartCatalog catalog, Part part)
    {
        var drawnTo = graphics.Values.SelectMany(g => new[] { g.Start, g.End }).OfType<PinGraphicAnchor>().Where(a => a.Symbol == symbol.Id).Select(a => a.Pin).ToList();
        if (symbol.IsBox)
        {
            // CR-50: the box keeps the channels the new part has, and takes those that hold a pin a wire is drawn to.
            var box = ChannelBox.Follow(document, catalog, part, symbol.Box.Select(f => f with { Id = RoleMap.GetValueOrDefault(f.Id, f.Id) }), drawnTo);
            return symbol with { Box = box ?? [] };
        }

        var role = symbol.Function is { } old ? RoleMap.GetValueOrDefault(old, old) : null;
        var definition = role is not null ? SymbolResolver.Find(document, catalog, part, role) : null;
        var shown = definition is not null && drawnTo.All(pin => Draws(definition, pin)) ? definition : null;
        return SymbolResolver.KeepChoice(document, catalog, document.Devices[DeviceId], symbol with { Function = shown is null ? null : role });
    }

    private static bool Draws(SymbolDef definition, LocalPinRef pin) => definition.PinAnchors.Any(a => a.Pin == pin);

    /// <summary>
    /// Moves the <see cref="Split"/> roles to their new devices and deletes the symbols of <see cref="RemoveRoles"/>,
    /// before the part changes, so the rest of the change sees only what stays on the device.
    /// </summary>
    private CommandResult SeparateRoles(ProjectDocument document, CommandContext context, Device device, string subject)
    {
        if (!DeviceParts.TryBody(document, context.Parts, device, out var oldPart))
        {
            return CommandErrors.NotFound("Part", DeviceParts.MainText(device));
        }

        var deviceId = device.Id;
        foreach (var (role, target) in Split)
        {
            if (PartFunctions.Find(document, context.Parts, oldPart, role) is not { } map)
            {
                return CommandResult.Failure("CHANGE_PART_ROLE_UNKNOWN", $"The part has no role '{role}'.", subject);
            }

            if (DeviceParts.MainId(target) != DeviceParts.MainId(device) || document.Devices.ContainsKey(target.Id))
            {
                return CommandResult.Failure("CHANGE_PART_SPLIT_INVALID", $"Role '{role}' must go to a new device of the old part.", subject);
            }

            var pins = map.Points.Values.ToHashSet();
            if (device.HarnessConnectors.Values.Any(c => c.Cavities.Keys.Any(cavity => pins.Contains(new LocalPinRef(c.PortId, cavity)))))
            {
                // Harness data is never moved or dropped silently: the user frees the pin in the harness first.
                return CommandResult.Failure("CHANGE_PART_SPLIT_HARNESS", $"A pin of role '{role}' is assigned in a harness; remove it there first.", subject);
            }

            // The role's pins keep their names on the new device (same part): an identity map.
            var identity = pins.ToDictionary(p => p, p => p);
            if (DocumentEdits.SplitsBusMember(document, deviceId, target.Id, identity))
            {
                return CommandResult.Failure("CHANGE_PART_BUS_MEMBER_SPLIT", $"A bus member of role '{role}' would be torn between two devices.", subject);
            }

            // The role's own symbols go with it; another symbol of the device (its generated box, a bound symbol) that
            // has a wire drawn to one of these pins would keep a drawing on a pin of another device: the user redraws first.
            if (document.Sheets.Values.Any(sheet => sheet.WireGraphics.Values
                .SelectMany(g => new[] { g.Start, g.End }).OfType<PinGraphicAnchor>()
                .Any(a => pins.Contains(a.Pin) && sheet.Symbols.TryGetValue(a.Symbol, out var s) && s.DeviceId == deviceId && s.Function != role)))
            {
                return CommandResult.Failure("CHANGE_PART_SPLIT_DRAWN_ELSEWHERE", $"A pin of role '{role}' has a wire drawn on another symbol of the device; delete that symbol or its wire first.", subject);
            }

            document = document with { Devices = document.Devices.Add(target.Id, DocumentEdits.SyncHarnessConnectors(DeviceParts.WithMain(document, context.Parts, target, oldPart), oldPart)) };
            document = DocumentEdits.MovePins(document, deviceId, target.Id, identity);
            document = document with
            {
                Sheets = document.Sheets.UpdateAll(sheet => sheet with
                {
                    Symbols = sheet.Symbols.UpdateAll(s => s.DeviceId == deviceId && s.Function == role ? s with { DeviceId = target.Id } : s),
                }),
            };
            device = document.Devices[deviceId];
        }

        if (RemoveRoles.Count > 0)
        {
            var removed = RemoveRoles.ToHashSet(StringComparer.Ordinal);
            var pinsRemoved = PartFunctions.Of(document, context.Parts, oldPart).Where(f => removed.Contains(f.Id)).SelectMany(f => f.Points.Values).ToHashSet();
            document = document with
            {
                Sheets = document.Sheets.UpdateAll(sheet => sheet.Symbols.Values
                    .Where(s => s.DeviceId == deviceId && s.Functions.Any(removed.Contains)).Select(s => s.Id).ToList()
                    .Aggregate(sheet, (left, id) => DocumentEdits.RemoveFunctions(left, id, removed, pinsRemoved))),
            };
        }

        return CommandResult.Success(document);
    }

    /// <summary>
    /// ADR 0023 §8: what the project gave a function (values, signal, load, notes, an alternative type) follows its pins to the
    /// new part's function that holds the first of them; the type only when the new template allows it.
    /// </summary>
    private ValueDictionary<string, DeviceFunction> Carried(ProjectDocument document, IPartCatalog catalog, Part part, Device before, ValueDictionary<string, DeviceFunction> functions)
    {
        foreach (var old in before.Functions.Values.Where(f => f.HasOwnData || IsAlternative(document, catalog, before, f)))
        {
            var pins = old.Points.Values.Where(PinMap.ContainsKey).Select(p => PinMap[p]).ToHashSet();
            var target = functions.FirstOrDefault(f => f.Value.Points.Values.Any(pins.Contains));
            if (target.Key is null)
            {
                continue;
            }

            var template = target.Value.PartFunction is { } id ? PartFunctions.Find(document, catalog, part, id) : null;
            var type = template is not null && template.Alternatives.Contains(old.Type) ? old.Type : target.Value.Type;
            functions = functions.SetItem(target.Key, target.Value with { Type = type, Values = old.Values, Signal = old.Signal, Load = old.Load, Notes = old.Notes });
        }

        return functions;
    }

    private static bool IsAlternative(ProjectDocument document, IPartCatalog catalog, Device device, DeviceFunction function) =>
        DeviceParts.TryBody(document, catalog, device, out var part)
        && function.PartFunction is { } id
        && PartFunctions.Find(document, catalog, part, id) is { } template
        && template.Type != function.Type;
}
