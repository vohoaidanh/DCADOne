// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Engine.Devices;

/// <summary>What <see cref="PartMatch.Suggest"/> proposes for a part change.</summary>
/// <param name="RoleMap">Old role → new role, for the old roles that find room.</param>
/// <param name="Unmatched">Placed old roles the new part has no room for (split to a new device by default, D-55).</param>
/// <param name="PinMap">Old pin → new pin.</param>
public sealed record PartMatchResult(
    ValueDictionary<string, string> RoleMap,
    ValueList<string> Unmatched,
    ValueDictionary<LocalPinRef, LocalPinRef> PinMap);

/// <summary>
/// MD-10: a part change matched by function, not by pin position. Roles pair by kind and order (a changeover stands in
/// for an NO or an NC, same symbol first); their pins pair through the symbol pins of the two maps, or by function
/// (common / NO / NC, coil ends) when the symbols differ. Pins on no role pair by I/O channel (kind and channel name,
/// then kind in order), then by pin id, then by pin name.
/// </summary>
public static class PartMatch
{
    /// <param name="forced">Choices the user made: old role → new role, or null for "no room" (split or delete).</param>
    /// <param name="deleted">
    /// Old roles whose symbols the user deletes (ChangeDevicePart.RemoveRoles): their pins stay on the device and pair
    /// like any other pin, so the wires on them are kept where the new part has the pins.
    /// </param>
    public static PartMatchResult Suggest(
        ProjectDocument document,
        IPartCatalog catalog,
        DeviceId deviceId,
        Part newPart,
        IReadOnlyDictionary<string, string?>? forced = null,
        IReadOnlySet<string>? deleted = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(newPart);
        var device = document.Devices[deviceId];
        if (!PartResolver.TryResolve(document, catalog, device.PartId, out var oldPart))
        {
            return new PartMatchResult(ValueDictionary<string, string>.Empty, [], ValueDictionary<LocalPinRef, LocalPinRef>.Empty);
        }

        var oldPieces = DeviceFunctions.Of(document, catalog, deviceId);
        var newRoles = DeviceFunctions.RolesOf(document, catalog, newPart).ToList();
        var oldLinks = PartPins.EffectiveInternalLinks(oldPart, device.DynamicPinCount).ToList();
        // The device keeps its dynamic pin count across a part change (ChangeDevicePart), so the new part's pins use it.
        var newLinks = PartPins.EffectiveInternalLinks(newPart, device.DynamicPinCount).ToList();
        var roleMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var unmatched = new List<string>();
        var pinMap = new Dictionary<LocalPinRef, LocalPinRef>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        // Placed roles choose first, so a free old role never takes the room a drawn one needs.
        foreach (var old in oldPieces.Where(p => p.Role is not null).OrderBy(p => p.IsFree))
        {
            var oldMap = oldPart.SymbolMaps.First(m => m.Role == old.Role);
            var choice = forced is not null && forced.TryGetValue(old.Role!, out var wanted)
                ? newRoles.FirstOrDefault(n => n.Role == wanted && !taken.Contains(n.Role!))
                : ChooseRole(old, oldMap.Symbol, newRoles.Where(n => !taken.Contains(n.Role!)), n => newPart.SymbolMaps.First(m => m.Role == n.Role).Symbol);
            if (choice is null)
            {
                if (!old.IsFree && deleted?.Contains(old.Role!) != true)
                {
                    unmatched.Add(old.Role!);
                }

                continue;
            }

            taken.Add(choice.Role!);
            roleMap[old.Role!] = choice.Role!;
            var pairs = PairRolePins(old, oldMap, oldLinks, choice, newPart.SymbolMaps.First(m => m.Role == choice.Role), newLinks);
            foreach (var (from, to) in pairs.Where(p => !pinMap.ContainsKey(p.Item1) && !pinMap.ContainsValue(p.Item2)))
            {
                pinMap[from] = to;
            }
        }

        // The pins of a role that goes to another device are not this device's to map.
        var leaving = unmatched.SelectMany(r => oldPieces.First(p => p.Role == r).Pins).ToHashSet();
        var oldRest = PartPins.Enumerate(oldPart, device.DynamicPinCount).Where(p => !pinMap.ContainsKey(p) && !leaving.Contains(p)).ToList();
        var newRest = PartPins.Enumerate(newPart, device.DynamicPinCount).Where(p => !pinMap.ContainsValue(p)).ToList();
        void Pair(Func<LocalPinRef, LocalPinRef, bool> same)
        {
            foreach (var from in oldRest.Where(p => !pinMap.ContainsKey(p)).ToList())
            {
                foreach (var to in newRest.Where(to => !pinMap.ContainsValue(to) && same(from, to)).Take(1))
                {
                    pinMap[from] = to;
                }
            }
        }

        IoChannel? OldIo(LocalPinRef p) => PartPins.FindPinDef(oldPart, p)?.Io;
        IoChannel? NewIo(LocalPinRef p) => PartPins.FindPinDef(newPart, p)?.Io;
        string OldName(LocalPinRef p) => PartPins.FindPinDef(oldPart, p)?.Name ?? string.Empty;
        string NewName(LocalPinRef p) => PartPins.FindPinDef(newPart, p)?.Name ?? string.Empty;
        Pair((a, b) => OldIo(a) is { ChannelName.Length: > 0 } x && NewIo(b) is { } y && x.Kind == y.Kind && x.ChannelName == y.ChannelName);
        Pair((a, b) => a == b);
        Pair((a, b) => a.Pin == b.Pin);
        Pair((a, b) => OldIo(a) is { } x && NewIo(b) is { } y && x.Kind == y.Kind);
        Pair((a, b) => OldName(a).Length > 0 && string.Equals(OldName(a), NewName(b), StringComparison.OrdinalIgnoreCase));

        return new PartMatchResult(ValueDictionary.Create(roleMap), ValueList.From(unmatched), ValueDictionary.Create(pinMap));
    }

    /// <summary>
    /// MD-03: the free role of <paramref name="target"/> a placed role symbol can join, and how its pins pair (same symbol
    /// first, then the same kind, then a changeover for an NO or NC), or null when the target has no room.
    /// </summary>
    public static (string? Role, ValueDictionary<LocalPinRef, LocalPinRef> PinMap)? ForJoin(ProjectDocument document, IPartCatalog catalog, SheetId sheetId, SymbolInstanceId symbolId, DeviceId target)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!document.Sheets.TryGetValue(sheetId, out var sheet) || !sheet.Symbols.TryGetValue(symbolId, out var symbol))
        {
            return null;
        }

        if (symbol.Kind == SymbolInstanceKind.Generated)
        {
            return ForGeneratedJoin(document, catalog, symbol, target);
        }

        if (symbol.Role is not { } role
            || !document.Devices.TryGetValue(symbol.DeviceId, out var oldDevice) || !document.Devices.TryGetValue(target, out var targetDevice)
            || !PartResolver.TryResolve(document, catalog, oldDevice.PartId, out var oldPart)
            || !PartResolver.TryResolve(document, catalog, targetDevice.PartId, out var targetPart)
            || oldPart.SymbolMaps.FirstOrDefault(m => m.Role == role) is not { } oldMap)
        {
            return null;
        }

        var old = DeviceFunctions.Of(document, catalog, oldDevice.Id).FirstOrDefault(p => p.Role == role);
        var free = DeviceFunctions.Of(document, catalog, target).Where(p => p.Role is not null && p.IsFree).ToList();
        if (old is null)
        {
            return null;
        }

        var choice = ChooseRole(old, oldMap.Symbol, free, p => targetPart.SymbolMaps.First(m => m.Role == p.Role).Symbol);
        if (choice is null)
        {
            return null;
        }

        var pairs = PairRolePins(
            old,
            oldMap,
            PartPins.EffectiveInternalLinks(oldPart, oldDevice.DynamicPinCount).ToList(),
            choice,
            targetPart.SymbolMaps.First(m => m.Role == choice.Role),
            PartPins.EffectiveInternalLinks(targetPart, targetDevice.DynamicPinCount).ToList());
        return (choice.Role!, ValueDictionary.Create(pairs.DistinctBy(p => p.Item1).Select(p => new KeyValuePair<LocalPinRef, LocalPinRef>(p.Item1, p.Item2))));
    }

    /// <summary>
    /// MD-03: a generated symbol (a connector's or ECU's pins) joins as the target's free pins with the same ids (same
    /// port first, then the same pin id on any port); null when a pin it shows has no free counterpart.
    /// </summary>
    private static (string? Role, ValueDictionary<LocalPinRef, LocalPinRef> PinMap)? ForGeneratedJoin(ProjectDocument document, IPartCatalog catalog, SymbolInstance symbol, DeviceId target)
    {
        if (!document.Devices.TryGetValue(symbol.DeviceId, out var old) || !PartResolver.TryResolve(document, catalog, old.PartId, out var oldPart))
        {
            return null;
        }

        var free = DeviceFunctions.Of(document, catalog, target).Where(p => p.Role is null && p.IsFree).Select(p => p.Pins[0]).ToList();
        var map = new List<KeyValuePair<LocalPinRef, LocalPinRef>>();
        foreach (var pin in SymbolResolver.ShownPins(document, catalog, oldPart, old, symbol))
        {
            var match = free.Contains(pin) ? pin : free.FirstOrDefault(p => p.Pin == pin.Pin);
            if (match == default)
            {
                return null;
            }

            free.Remove(match);
            map.Add(new(pin, match));
        }

        return map.Count == 0 ? null : (null, ValueDictionary.Create(map));
    }

    /// <summary>MD-14: the device's free pins (on no role, drawn nowhere) whose channel supports <paramref name="kind"/>, in part order.</summary>
    public static IReadOnlyList<DeviceFunction> FreeChannels(ProjectDocument document, IPartCatalog catalog, DeviceId deviceId, IoKind kind)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(deviceId, out var device) || !PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return [];
        }

        return DeviceFunctions.Of(document, catalog, deviceId)
            .Where(p => p.Role is null && p.IsFree && PartPins.FindPinDef(part, p.Pins[0])?.Io is { } io && io.Supports(kind))
            .ToList();
    }

    /// <summary>
    /// MD-14, D-62: binds each pin of <paramref name="symbol"/> to the device's next free channel of the pin's kind,
    /// starting at <paramref name="from"/> (in part order, then from the start); a pin with no kind takes the next free pin
    /// of any kind. Null when a required pin finds nothing; an optional pin that finds nothing stays unbound.
    /// </summary>
    public static ValueDictionary<string, LocalPinRef>? BindFree(ProjectDocument document, IPartCatalog catalog, DeviceId deviceId, LibrarySymbol symbol, LocalPinRef? from)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(symbol);
        if (!document.Devices.TryGetValue(deviceId, out var device) || !PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return null;
        }

        var free = DeviceFunctions.Of(document, catalog, deviceId).Where(p => p.Role is null && p.IsFree).Select(p => p.Pins[0]).ToList();
        if (from is { } start && free.IndexOf(start) is > 0 and var at)
        {
            free = [.. free.Skip(at), .. free.Take(at)];
        }

        var taken = new HashSet<LocalPinRef>();
        var binding = new List<KeyValuePair<string, LocalPinRef>>();
        foreach (var pin in symbol.Pins)
        {
            var match = free.FirstOrDefault(p => !taken.Contains(p)
                && (pin.IoKind is not { } kind || PartPins.FindPinDef(part, p)?.Io is { } io && io.Supports(kind)));
            if (match == default)
            {
                if (!pin.Optional)
                {
                    return null;
                }

                continue;
            }

            taken.Add(match);
            binding.Add(new(pin.Id, match));
        }

        return ValueDictionary.Create(binding);
    }

    /// <summary>
    /// MD-10, MD-03: the role of <paramref name="candidates"/> an old role goes to - one rule for a part change and a
    /// join: the same kind drawn by the same symbol first, then the same kind, then a changeover for an NO or NC (D-55).
    /// </summary>
    private static DeviceFunction? ChooseRole(DeviceFunction old, SymbolRef oldSymbol, IEnumerable<DeviceFunction> candidates, Func<DeviceFunction, SymbolRef> symbolOf)
    {
        var open = candidates.ToList();
        return open.Where(n => n.Kind == old.Kind).OrderBy(n => symbolOf(n) == oldSymbol ? 0 : 1).FirstOrDefault()
            ?? (old.Kind is FunctionKind.NormallyOpen or FunctionKind.NormallyClosed ? open.FirstOrDefault(n => n.Kind == FunctionKind.Changeover) : null);
    }

    /// <summary>How two paired roles' pins pair: through the symbol pins when both draw the same symbol, else by function.</summary>
    private static IEnumerable<(LocalPinRef, LocalPinRef)> PairRolePins(
        DeviceFunction old,
        SymbolMap oldMap,
        List<InternalLink> oldLinks,
        DeviceFunction @new,
        SymbolMap newMap,
        List<InternalLink> newLinks) =>
        newMap.Symbol == oldMap.Symbol
            ? oldMap.PinMap.Where(e => newMap.PinMap.ContainsKey(e.Key)).Select(e => (e.Value, newMap.PinMap[e.Key]))
            : ByFunction(old, oldLinks, @new, newLinks);

    /// <summary>Pairs two roles' pins by what each pin does: a contact's common, NO and NC ends; otherwise by drawing order.</summary>
    private static List<(LocalPinRef, LocalPinRef)> ByFunction(DeviceFunction old, List<InternalLink> oldLinks, DeviceFunction @new, List<InternalLink> newLinks)
    {
        var a = Functions(old, oldLinks);
        var b = Functions(@new, newLinks);
        var pairs = a.Where(e => b.ContainsKey(e.Key)).Select(e => (e.Value, b[e.Key])).ToList();
        if (pairs.Count == 0 && a.Keys.All(k => k.StartsWith("id:", StringComparison.Ordinal)) && old.Pins.Count == @new.Pins.Count)
        {
            // Two drawings of one function whose pins share no id (A1/A2 against 85/86): drawing order is all there is.
            pairs = [.. old.Pins.Zip(@new.Pins)];
        }

        return pairs;
    }

    private static Dictionary<string, LocalPinRef> Functions(DeviceFunction piece, List<InternalLink> links)
    {
        var inside = links.Where(l => piece.Pins.Contains(l.A) && piece.Pins.Contains(l.B)).ToList();
        var no = inside.FirstOrDefault(l => l.Kind == InternalLinkKind.ContactNO);
        var nc = inside.FirstOrDefault(l => l.Kind == InternalLinkKind.ContactNC);
        var result = new Dictionary<string, LocalPinRef>(StringComparer.Ordinal);
        if (no is null && nc is null)
        {
            // No contact links: a pin is known by its id (85 on both relays); drawing order is only the last resort.
            foreach (var pin in piece.Pins)
            {
                result[$"id:{pin.Pin}"] = pin;
            }

            return result;
        }

        // The common end is the pin both links share; with one link, the end drawn first.
        var single = no ?? nc!;
        var common = no is not null && nc is not null && (no.A == nc.A || no.A == nc.B) ? no.A
            : no is not null && nc is not null && (no.B == nc.A || no.B == nc.B) ? no.B
            : piece.Pins.IndexOf(single.A) <= piece.Pins.IndexOf(single.B) ? single.A : single.B;
        result["common"] = common;
        if (no is not null)
        {
            result["no"] = no.A == common ? no.B : no.A;
        }

        if (nc is not null)
        {
            result["nc"] = nc.A == common ? nc.B : nc.A;
        }

        return result;
    }
}
