// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// MD-03, CORE-F8, D-50: moves a placed symbol to a free <see cref="Role"/> of the <see cref="Target"/> device. Every wire
/// end on a pin the symbol shows moves through <see cref="PinMap"/> (old device pin → target pin), with its drawings, pin
/// notes, I/O assignments, bus members and shields; a wired pin with no counterpart refuses the whole join. The old device
/// goes when nothing is left on it (a provisional device made by symbol-first placing). Harness data is never moved or
/// dropped silently: a moved pin assigned in a harness refuses the join.
/// </summary>
public sealed record JoinSymbolToDevice(
    SheetId SheetId,
    SymbolInstanceId SymbolId,
    DeviceId Target,
    string Role,
    ValueDictionary<LocalPinRef, LocalPinRef> PinMap) : DocumentCommand
{
    public override string Description => "Join symbol to device";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(PinMap);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.TryGetValue(SymbolId, out var symbol))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        if (!document.Devices.TryGetValue(Target, out var target))
        {
            return CommandErrors.NotFound("Device", Target);
        }

        var subject = $"symbol:{SymbolId}";
        if (symbol.DeviceId == Target)
        {
            return CommandResult.Failure("JOIN_SAME_DEVICE", "The symbol already belongs to this device.", subject);
        }

        if (SymbolLock.IsLocked(symbol))
        {
            return CommandResult.Failure("JOIN_LOCKED", "The symbol is locked.", subject);
        }

        if (!document.Devices.TryGetValue(symbol.DeviceId, out var old)
            || !PartResolver.TryResolve(document, context.Parts, old.PartId, out var oldPart))
        {
            return CommandErrors.NotFound("Device", symbol.DeviceId);
        }

        if (!PartResolver.TryResolve(document, context.Parts, target.PartId, out var targetPart))
        {
            return CommandErrors.NotFound("Part", target.PartId);
        }

        var placedOnTarget = document.Sheets.Values.SelectMany(s => s.Symbols.Values).Any(s => s.DeviceId == Target && s.SymbolId == Role);
        if (targetPart.SymbolMaps.All(m => m.Role != Role) || placedOnTarget)
        {
            return CommandResult.Failure("JOIN_NO_FREE", $"{target.Tag} has no free '{Role}'.", subject);
        }

        var moved = SymbolResolver.ShownPins(document, context.Parts, oldPart, old, symbol).ToHashSet();
        var wired = document.Wires.Values.SelectMany(w => new[] { w.A, w.B }).Where(p => p.Device == old.Id && moved.Contains(p.Local)).Select(p => p.Local).ToHashSet();
        foreach (var pin in wired.Where(p => !PinMap.ContainsKey(p)))
        {
            return CommandResult.Failure("JOIN_PIN_MISSING", $"{target.Tag} · {Role} has no pin for {pin}.", subject);
        }

        foreach (var pin in PinMap.Values.Where(p => !PartPins.Contains(targetPart, p, target.DynamicPinCount)))
        {
            return CommandResult.Failure("JOIN_PIN_MISSING", $"{target.Tag} has no pin '{pin}'.", subject);
        }

        if (old.HarnessConnectors.Values.Any(c => c.Cavities.Keys.Any(cavity => moved.Contains(new LocalPinRef(c.PortId, cavity)))))
        {
            return CommandResult.Failure("JOIN_HARNESS_DATA", $"A pin of {old.Tag} is assigned in a harness; remove it there first.", subject);
        }

        bool Takes(LocalPinRef pin) => moved.Contains(pin) && PinMap.ContainsKey(pin);
        PinRef Follow(PinRef pin) => pin.Device == old.Id && Takes(pin.Local) ? new PinRef(Target, PinMap[pin.Local].Port, PinMap[pin.Local].Pin) : pin;
        GraphicAnchor FollowAnchor(GraphicAnchor anchor) =>
            anchor is PinGraphicAnchor at && at.Symbol == SymbolId && PinMap.TryGetValue(at.Pin, out var to) ? at with { Pin = to } : anchor;

        var joined = target with
        {
            PinNotes = target.PinNotes.SetItems(old.PinNotes.Where(n => Takes(n.Key)).Select(n => new KeyValuePair<LocalPinRef, string>(PinMap[n.Key], n.Value))),
            IoAssignments = target.IoAssignments.SetItems(old.IoAssignments.Where(a => Takes(a.Key)).Select(a => new KeyValuePair<LocalPinRef, IoAssignment>(PinMap[a.Key], a.Value with { Pin = PinMap[a.Key] }))),
        };
        var left = old with
        {
            PinNotes = ValueDictionary.Create(old.PinNotes.Where(n => !Takes(n.Key))),
            IoAssignments = ValueDictionary.Create(old.IoAssignments.Where(a => !Takes(a.Key))),
        };
        var result = document with
        {
            Devices = document.Devices.SetItem(Target, joined).SetItem(old.Id, left),
            Wires = document.Wires.UpdateAll(w => w with { A = Follow(w.A), B = Follow(w.B) }),
            Networks = document.Networks.UpdateAll(n => n with
            {
                Members = ValueList.From(n.Members.Select(m => m.Device == old.Id && Takes(m.High)
                    ? new BusMember(Target, PinMap[m.High], m.Low is { } low && Takes(low) ? PinMap[low] : null)
                    : m)),
            }),
            Cables = document.Cables.UpdateAll(c => c with
            {
                ShieldA = c.ShieldA is { } a ? Follow(a) : null,
                ShieldB = c.ShieldB is { } b ? Follow(b) : null,
            }),
            Sheets = document.Sheets.SetItem(SheetId, sheet with
            {
                Symbols = sheet.Symbols.SetItem(SymbolId, symbol with { DeviceId = Target, SymbolId = Role, PinSubset = [] }),
                WireGraphics = sheet.WireGraphics.UpdateAll(g => g with { Start = FollowAnchor(g.Start), End = FollowAnchor(g.End) }),
            }),
        };

        return CommandResult.Success(IsEmpty(result, left) ? result with { Devices = result.Devices.Remove(old.Id) } : result);
    }

    /// <summary>The old device holds nothing any more: no symbol, wire, bus member, shield, child, harness data or plugin data.</summary>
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
