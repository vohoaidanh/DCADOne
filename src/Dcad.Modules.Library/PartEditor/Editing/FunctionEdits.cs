// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The named edits of a component's functions (D-82…D-86): each is one undo step and changes the part's maps and the
/// symbols it owns together. The screens (the structure tree, the function's Properties, a New component type) only
/// make these.
/// </summary>
public static class FunctionEdits
{
    /// <summary>The role a function drawn by <paramref name="symbol"/> takes: the last part of its id as a role name
    /// (<c>dcad.iec/relay-coil</c> → <c>relay-coil</c>), with <c>-2</c>, <c>-3</c>… when the part has that role.</summary>
    public static string RoleFor(Part part, SymbolRef symbol)
    {
        ArgumentNullException.ThrowIfNull(part);
        var name = symbol.Value[(symbol.Value.LastIndexOf('/') + 1)..];
        var role = new string([.. name.Select(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : '-')]).Trim('-');
        role = role.Length == 0 ? "symbol" : role;
        var free = role;
        for (var i = 2; part.Functions.Any(m => m.Id == free); i++)
        {
            free = role + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return free;
    }

    /// <summary>*Add function ▸ From a library symbol…* (DL-09, CE §9): a new role drawn by it, auto-mapped.</summary>
    public static IPartEdit AddFromSymbol(Part part, LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return UseSymbol(RoleFor(part, symbol.Id), symbol);
    }

    /// <summary>From a library symbol (DL-09) or *Choose another symbol*: the role draws with it, auto-mapped.</summary>
    public static IPartEdit UseSymbol(string role, LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepUseSymbol, role, symbol.Id.Value), d =>
            WithMap(d, new PartFunction { Id = role, Type = FunctionTypes.ForSymbol(symbol), Symbol = symbol.Id, Points = AutoMapped(d.Part, symbol, existing: null) }));
    }

    /// <summary>The role goes; an own symbol no other role uses goes with it.</summary>
    public static IPartEdit Remove(string role) =>
        new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepRemoveFunction, role), d =>
        {
            if (d.Part.Functions.FirstOrDefault(m => m.Id == role) is not { } map)
            {
                return d;
            }

            var part = d.Part with { Functions = [.. d.Part.Functions.Where(m => m.Id != role)] };
            var next = d.WithPart(part);
            return part.Functions.Any(m => m.Symbol == map.Symbol) ? next : next.WithoutSymbol(map.Drawn());
        });

    public static IPartEdit Rename(string role, string newRole) =>
        new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepRenameFunction, role, newRole), d =>
            d.Part.Functions.Any(m => m.Id == newRole)
                ? d
                : d.WithPart(d.Part with { Functions = [.. d.Part.Functions.Select(m => m.Id == role ? m with { Id = newRole } : m)] }));

    /// <summary>*Auto-map* (PE-07): the symbol pins left out of the map take the part pin of the same id, then the part
    /// pins no symbol pin of this role draws yet, in order.</summary>
    public static IPartEdit AutoMap(string role, LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepAutoMap, role), d =>
            d.Part.Functions.FirstOrDefault(m => m.Id == role) is { } map
                ? WithMap(d, map with { Points = AutoMapped(d.Part, symbol, map.Points) })
                : d);
    }

    /// <summary>A change of a symbol the part owns (a drawing tool's step). The first change of a writable library symbol
    /// only this part uses takes it into the draft under its own id, so the save writes it back.</summary>
    public static IPartEdit ChangeSymbol(string description, LibrarySymbol basis, Func<LibrarySymbol, LibrarySymbol> change)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(change);
        return new ComponentEdit(description, d => d.WithSymbol(change(d.Symbols.TryGetValue(basis.Id, out var own) ? own : basis)));
    }

    /// <summary>The draft with <paramref name="map"/> for its role: replaced in place, else added last.</summary>
    internal static ComponentDraft WithMap(ComponentDraft draft, PartFunction map)
    {
        var maps = draft.Part.Functions;
        var index = maps.ToList().FindIndex(m => m.Id == map.Id);
        ValueList<PartFunction> next = index < 0 ? [.. maps, map] : [.. maps.Select((m, i) => i == index ? map : m)];
        return draft.WithPart(draft.Part with { Functions = next });
    }

    internal static ValueDictionary<string, LocalPinRef> AutoMapped(Part part, LibrarySymbol symbol, ValueDictionary<string, LocalPinRef>? existing)
    {
        var map = (existing ?? ValueDictionary<string, LocalPinRef>.Empty).Where(kv => symbol.Pins.Any(p => p.Id == kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        var partPins = part.ConnectionPoints.SelectMany(port => port.Pins.Select(pin => new LocalPinRef(port.Id, pin.Id))).ToList();
        foreach (var pin in symbol.Pins.Where(p => !map.ContainsKey(p.Id)))
        {
            var same = partPins.FindIndex(p => p.Pin == pin.Id && !map.ContainsValue(p));
            if (same >= 0)
            {
                map[pin.Id] = partPins[same];
            }
        }

        var free = new Queue<LocalPinRef>(partPins.Where(p => !map.ContainsValue(p)));
        foreach (var pin in symbol.Pins.Where(p => !map.ContainsKey(p.Id)))
        {
            if (free.Count == 0)
            {
                break;
            }

            map[pin.Id] = free.Dequeue();
        }

        return ValueDictionary.Create(map);
    }
}
