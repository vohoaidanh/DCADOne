// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// What joining (MD-03) and binding (ADR 0021 §7) share: a placed symbol is re-pointed, and what is on the pins it
/// shows moves through a pin map (old device pin → target pin), on the same device or to another one. A wired pin with
/// no counterpart refuses; harness data on a moved pin refuses; an old device left with nothing goes.
/// </summary>
internal static class SymbolMove
{
    public static CommandResult Apply(
        ProjectDocument document,
        IPartCatalog catalog,
        SheetId sheetId,
        SymbolInstance symbol,
        DeviceId targetId,
        ValueDictionary<LocalPinRef, LocalPinRef> pinMap,
        SymbolInstance moved,
        string codePrefix)
    {
        var subject = $"symbol:{symbol.Id}";
        if (SymbolLock.IsLocked(symbol))
        {
            return CommandResult.Failure($"{codePrefix}_LOCKED", "The symbol is locked.", subject);
        }

        if (!document.Devices.TryGetValue(symbol.DeviceId, out var old) || !PartResolver.TryResolve(document, catalog, old.PartId, out var oldPart))
        {
            return CommandErrors.NotFound("Device", symbol.DeviceId);
        }

        if (!document.Devices.TryGetValue(targetId, out var target) || !PartResolver.TryResolve(document, catalog, target.PartId, out var targetPart))
        {
            return CommandErrors.NotFound("Device", targetId);
        }

        var shown = SymbolResolver.ShownPins(document, catalog, oldPart, old, symbol).ToHashSet();
        var wired = document.Wires.Values.SelectMany(w => new[] { w.A, w.B }).Where(p => p.Device == old.Id && shown.Contains(p.Local)).Select(p => p.Local).ToHashSet();
        foreach (var pin in wired.Where(p => !pinMap.ContainsKey(p)))
        {
            return CommandResult.Failure($"{codePrefix}_PIN_MISSING", $"{target.Tag} has no pin for {pin}.", subject);
        }

        foreach (var pin in pinMap.Values.Where(p => !PartPins.Contains(targetPart, p, target.DynamicPinCount)))
        {
            return CommandResult.Failure($"{codePrefix}_PIN_MISSING", $"{target.Tag} has no pin '{pin}'.", subject);
        }

        bool Takes(LocalPinRef pin) => shown.Contains(pin) && pinMap.ContainsKey(pin) && (old.Id != targetId || pinMap[pin] != pin);
        if (old.HarnessConnectors.Values.Any(c => c.Cavities.Keys.Any(cavity => Takes(new LocalPinRef(c.PortId, cavity)))))
        {
            return CommandResult.Failure($"{codePrefix}_HARNESS_DATA", $"A pin of {old.Tag} is assigned in a harness; remove it there first.", subject);
        }

        PinRef Follow(PinRef pin) => pin.Device == old.Id && Takes(pin.Local) ? new PinRef(targetId, pinMap[pin.Local].Port, pinMap[pin.Local].Pin) : pin;
        GraphicAnchor FollowAnchor(GraphicAnchor anchor) =>
            anchor is PinGraphicAnchor at && at.Symbol == symbol.Id && pinMap.TryGetValue(at.Pin, out var to) ? at with { Pin = to } : anchor;

        // Notes and I/O assignments go with their pins; on one device they are re-keyed in place.
        var notes = old.PinNotes.Where(n => Takes(n.Key)).Select(n => new KeyValuePair<LocalPinRef, string>(pinMap[n.Key], n.Value)).ToList();
        var io = old.IoAssignments.Where(a => Takes(a.Key)).Select(a => new KeyValuePair<LocalPinRef, IoAssignment>(pinMap[a.Key], a.Value with { Pin = pinMap[a.Key] })).ToList();
        var left = old with
        {
            PinNotes = ValueDictionary.Create(old.PinNotes.Where(n => !Takes(n.Key))),
            IoAssignments = ValueDictionary.Create(old.IoAssignments.Where(a => !Takes(a.Key))),
        };
        var receiver = old.Id == targetId ? left : target;
        receiver = receiver with { PinNotes = receiver.PinNotes.SetItems(notes), IoAssignments = receiver.IoAssignments.SetItems(io) };
        var devices = old.Id == targetId ? document.Devices.SetItem(old.Id, receiver) : document.Devices.SetItem(old.Id, left).SetItem(targetId, receiver);

        var sheet = document.Sheets[sheetId];
        var result = document with
        {
            Devices = devices,
            Wires = document.Wires.UpdateAll(w => w with { A = Follow(w.A), B = Follow(w.B) }),
            Networks = document.Networks.UpdateAll(n => n with
            {
                Members = ValueList.From(n.Members.Select(m => m.Device == old.Id && Takes(m.High)
                    ? new BusMember(targetId, pinMap[m.High], m.Low is { } low && Takes(low) ? pinMap[low] : null)
                    : m)),
            }),
            Cables = document.Cables.UpdateAll(c => c with
            {
                ShieldA = c.ShieldA is { } a ? Follow(a) : null,
                ShieldB = c.ShieldB is { } b ? Follow(b) : null,
            }),
            Sheets = document.Sheets.SetItem(sheetId, sheet with
            {
                Symbols = sheet.Symbols.SetItem(symbol.Id, moved),
                WireGraphics = sheet.WireGraphics.UpdateAll(g => g with { Start = FollowAnchor(g.Start), End = FollowAnchor(g.End) }),
            }),
        };

        return CommandResult.Success(old.Id != targetId && IsEmpty(result, result.Devices[old.Id]) ? result with { Devices = result.Devices.Remove(old.Id) } : result);
    }

    /// <summary>The device holds nothing any more: no symbol, wire, bus member, shield, child, harness data or plugin data.</summary>
    private static bool IsEmpty(ProjectDocument document, Device device) =>
        device.Ext.Count == 0
        && device.PinNotes.Count == 0
        && device.IoAssignments.Count == 0
        && device.HarnessConnectors.Values.All(c => c.HarnessId is null && c.NodeId is null && c.Cavities.Count == 0 && c.Ext.Count == 0)
        && !document.Sheets.Values.Any(s => s.Symbols.Values.Any(x => x.DeviceId == device.Id))
        && !document.Wires.Values.Any(w => w.A.Device == device.Id || w.B.Device == device.Id)
        && !document.Networks.Values.Any(n => n.Members.Any(m => m.Device == device.Id))
        && !document.Cables.Values.Any(c => c.ShieldA?.Device == device.Id || c.ShieldB?.Device == device.Id)
        && !document.Devices.Values.Any(d => d.ParentId == device.Id);
}
