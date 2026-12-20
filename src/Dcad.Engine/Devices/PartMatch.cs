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
        if (!DeviceParts.TryBody(document, catalog, device, out var oldPart))
        {
            return new PartMatchResult(ValueDictionary<string, string>.Empty, [], ValueDictionary<LocalPinRef, LocalPinRef>.Empty);
        }

        var oldPieces = FunctionPlacements.Of(document, catalog, deviceId);
        var newRoles = FunctionPlacements.RolesOf(document, catalog, newPart).ToList();
        var oldLinks = DevicePins.Links(document, catalog, device, oldPart).ToList();
        var newLinks = DevicePins.Links(document, catalog, device, newPart).ToList();
        var oldFunctions = PartFunctions.Of(document, catalog, oldPart);
        var newFunctions = PartFunctions.Of(document, catalog, newPart);
        SymbolRef? SymbolOf(PartFunction function) => SymbolResolver.SymbolOf(document, catalog, function);
        var roleMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var unmatched = new List<string>();
        var pinMap = new Dictionary<LocalPinRef, LocalPinRef>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        // ADR 0023 §3: a device with no part is its functions - a role takes only a function of its block (or one that allows it).

        // Placed roles choose first, so a free old role never takes the room a drawn one needs.
        foreach (var old in oldPieces.Where(p => p.Role is not null).OrderBy(p => p.IsFree))
        {
            var oldMap = oldFunctions.First(m => m.Id == old.Role);
            var choice = forced is not null && forced.TryGetValue(old.Role!, out var wanted)
                ? newRoles.FirstOrDefault(n => n.Role == wanted && !taken.Contains(n.Role!))
                : ChooseRole(old, oldMap, newRoles.Where(n => !taken.Contains(n.Role!)), n => newFunctions.First(m => m.Id == n.Role), SymbolOf);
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
            var pairs = PairRolePins(old, oldMap, oldLinks, choice, newFunctions.First(m => m.Id == choice.Role), newLinks);
            foreach (var (from, to) in pairs.Where(p => !pinMap.ContainsKey(p.Item1) && !pinMap.ContainsValue(p.Item2)))
            {
                pinMap[from] = to;
            }
        }

        // The pins of a role that goes to another device are not this device's to map.
        var leaving = unmatched.SelectMany(r => oldPieces.First(p => p.Role == r).Pins).ToHashSet();
        var oldRest = DevicePins.Of(device, oldPart).Where(p => !pinMap.ContainsKey(p) && !leaving.Contains(p)).ToList();
        var newRest = DevicePins.Of(device, newPart).Where(p => !pinMap.ContainsValue(p)).ToList();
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

        // ADR 0023 §8: a pin's channel is the I/O function that holds it - its name and block's kind, then its point.
        var oldIo = Channels(document, catalog, oldPart);
        var newIo = Channels(document, catalog, newPart);
        (string Name, IoKind Kind, string Point)? OldIo(LocalPinRef p) => oldIo.TryGetValue(p, out var c) ? c : null;
        (string Name, IoKind Kind, string Point)? NewIo(LocalPinRef p) => newIo.TryGetValue(p, out var c) ? c : null;
        string OldName(LocalPinRef p) => PartPins.FindPinDef(oldPart, p)?.Name ?? string.Empty;
        string NewName(LocalPinRef p) => PartPins.FindPinDef(newPart, p)?.Name ?? string.Empty;
        Pair((a, b) => OldIo(a) is { Name.Length: > 0 } x && NewIo(b) is { } y && x == y);
        Pair((a, b) => a == b);
        Pair((a, b) => a.Pin == b.Pin);
        Pair((a, b) => OldIo(a) is { } x && NewIo(b) is { } y && x.Kind == y.Kind && x.Point == y.Point);
        Pair((a, b) => OldName(a).Length > 0 && string.Equals(OldName(a), NewName(b), StringComparison.OrdinalIgnoreCase));

        return new PartMatchResult(ValueDictionary.Create(roleMap), ValueList.From(unmatched), ValueDictionary.Create(pinMap));
    }

    // The channel of each pin of a part: the name (the part function's, else its id), the block's kind and the point.
    private static Dictionary<LocalPinRef, (string Name, IoKind Kind, string Point)> Channels(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        var channels = new Dictionary<LocalPinRef, (string Name, IoKind Kind, string Point)>();
        foreach (var function in PartFunctions.Of(document, catalog, part))
        {
            if (FunctionTypes.TryFind(document, catalog, function.Type, out var block) && block.Io is { } kind)
            {
                foreach (var (point, pin) in function.Points)
                {
                    channels[pin] = (function.Name.Length > 0 ? function.Name : function.Id, kind, point);
                }
            }
        }

        return channels;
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

        if (symbol.IsBox)
        {
            // CR-51: the card of one channel drawn before its controller takes the first free channel of its kind, as a symbol does.
            var same = ForBoxJoin(document, catalog, symbol, target);
            if (same is not null || symbol.Only is null)
            {
                return same;
            }
        }
        else if (symbol.Function is null)
        {
            return ForGeneratedJoin(document, catalog, symbol, target);
        }

        if (symbol.Only is not { } role
            || !document.Devices.TryGetValue(symbol.DeviceId, out var oldDevice) || !document.Devices.TryGetValue(target, out var targetDevice)
            || !DeviceParts.TryBody(document, catalog, oldDevice, out var oldPart)
            || !DeviceParts.TryBody(document, catalog, targetDevice, out var targetPart)
            || PartFunctions.Find(document, catalog, oldPart, role) is not { } oldMap)
        {
            return null;
        }

        var old = FunctionPlacements.Of(document, catalog, oldDevice.Id).FirstOrDefault(p => p.Role == role);
        var free = FunctionPlacements.Of(document, catalog, target).Where(p => p.Role is not null && p.IsFree).ToList();
        if (old is null)
        {
            return null;
        }

        var targetFunctions = PartFunctions.Of(document, catalog, targetPart);
        var choice = ChooseRole(old, oldMap, free, p => targetFunctions.First(m => m.Id == p.Role), m => SymbolResolver.SymbolOf(document, catalog, m));
        if (choice is null)
        {
            return null;
        }

        var pairs = PairRolePins(
            old,
            oldMap,
            DevicePins.Links(document, catalog, oldDevice, oldPart).ToList(),
            choice,
            targetFunctions.First(m => m.Id == choice.Role),
            DevicePins.Links(document, catalog, targetDevice, targetPart).ToList());
        return (choice.Role!, ValueDictionary.Create(pairs.DistinctBy(p => p.Item1).Select(p => new KeyValuePair<LocalPinRef, LocalPinRef>(p.Item1, p.Item2))));
    }

    /// <summary>
    /// CR-50: a channel box joins a device whose part has the same channels (by id and block), each of them free - two boxes of one
    /// controller given one tag; null when one is drawn already or the part has no such channel.
    /// </summary>
    private static (string? Role, ValueDictionary<LocalPinRef, LocalPinRef> PinMap)? ForBoxJoin(ProjectDocument document, IPartCatalog catalog, SymbolInstance symbol, DeviceId target)
    {
        if (!document.Devices.TryGetValue(symbol.DeviceId, out var old) || !DeviceParts.TryBody(document, catalog, old, out var oldPart)
            || !document.Devices.TryGetValue(target, out var other) || !DeviceParts.TryBody(document, catalog, other, out var targetPart))
        {
            return null;
        }

        var placed = SymbolResolver.PlacedRoles(document, catalog, target);
        var map = new List<KeyValuePair<LocalPinRef, LocalPinRef>>();
        foreach (var id in symbol.Functions)
        {
            if (placed.Contains(id) || PartFunctions.Find(document, catalog, oldPart, id) is not { } from
                || PartFunctions.Find(document, catalog, targetPart, id) is not { } to || from.Type != to.Type
                || !from.Points.Keys.All(to.Points.ContainsKey))
            {
                return null;
            }

            map.AddRange(from.Points.Select(p => new KeyValuePair<LocalPinRef, LocalPinRef>(p.Value, to.Points[p.Key])));
        }

        return (null, ValueDictionary.Create(map.DistinctBy(p => p.Key)));
    }

    /// <summary>
    /// MD-03: a generated symbol (a connector's or ECU's pins) joins as the target's free pins with the same ids (same
    /// port first, then the same pin id on any port); null when a pin it shows has no free counterpart.
    /// </summary>
    private static (string? Role, ValueDictionary<LocalPinRef, LocalPinRef> PinMap)? ForGeneratedJoin(ProjectDocument document, IPartCatalog catalog, SymbolInstance symbol, DeviceId target)
    {
        if (!document.Devices.TryGetValue(symbol.DeviceId, out var old) || !DeviceParts.TryBody(document, catalog, old, out var oldPart))
        {
            return null;
        }

        var free = FunctionPlacements.Of(document, catalog, target).Where(p => p.Role is null && p.IsFree).Select(p => p.Pins[0]).ToList();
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

    /// <summary>
    /// MD-10, MD-03: the role of <paramref name="candidates"/> an old role goes to - one rule for a part change and a
    /// join: the same block (or one that allows it) drawn by the same symbol first, then the same block, then a changeover for
    /// an NO or NC (D-55).
    /// </summary>
    // Of the same kind: the same block first (an ECU's high-side output), then the same channel name (ADR 0023 §8), then the
    // same symbol.
    // P7: only a function of the same block or one that allows it, else a changeover for an NO or NC contact - a block of the
    // same kind (a horn for a lamp) is never taken.
    private static FunctionPlacement? ChooseRole(
        FunctionPlacement old,
        PartFunction oldMap,
        IEnumerable<FunctionPlacement> candidates,
        Func<FunctionPlacement, PartFunction> functionOf,
        Func<PartFunction, SymbolRef?> symbolOf)
    {
        var open = candidates.ToList();
        var sameBlock = open.Where(n => functionOf(n).Type == oldMap.Type || functionOf(n).Alternatives.Contains(oldMap.Type)).ToList();
        open = sameBlock.Count > 0 || old.Kind is not (FunctionKind.NormallyOpen or FunctionKind.NormallyClosed)
            ? sameBlock
            : [.. open.Where(n => n.Kind == FunctionKind.Changeover)];

        var oldSymbol = symbolOf(oldMap);
        return open.Where(n => n.Kind == old.Kind)
                .OrderBy(n => functionOf(n).Type == oldMap.Type ? 0 : 1)
                .ThenBy(n => oldMap.Name.Length > 0 && functionOf(n).Name == oldMap.Name ? 0 : 1)
                .ThenBy(n => symbolOf(functionOf(n)) == oldSymbol ? 0 : 1)
                .FirstOrDefault()
            ?? (old.Kind is FunctionKind.NormallyOpen or FunctionKind.NormallyClosed ? open.FirstOrDefault(n => n.Kind == FunctionKind.Changeover) : null);
    }

    /// <summary>
    /// How two paired roles' pins pair: through the points when both are the same block drawn by the same symbol (or both
    /// by their block's), else by function.
    /// </summary>
    private static IEnumerable<(LocalPinRef, LocalPinRef)> PairRolePins(
        FunctionPlacement old,
        PartFunction oldMap,
        List<InternalLink> oldLinks,
        FunctionPlacement @new,
        PartFunction newMap,
        List<InternalLink> newLinks) =>
        newMap.Symbol == oldMap.Symbol && newMap.Type == oldMap.Type
            ? oldMap.Points.Where(e => newMap.Points.ContainsKey(e.Key)).Select(e => (e.Value, newMap.Points[e.Key]))
            : ByFunction(old, oldLinks, @new, newLinks);

    /// <summary>Pairs two roles' pins by what each pin does: a contact's common, NO and NC ends; otherwise by drawing order.</summary>
    private static List<(LocalPinRef, LocalPinRef)> ByFunction(FunctionPlacement old, List<InternalLink> oldLinks, FunctionPlacement @new, List<InternalLink> newLinks)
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

    private static Dictionary<string, LocalPinRef> Functions(FunctionPlacement piece, List<InternalLink> links)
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
