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
    /// <summary>The id of a symbol a part draws itself (CE §9): <c>&lt;namespace&gt;/&lt;part slug&gt;[.&lt;role&gt;]</c>.</summary>
    public static SymbolRef OwnSymbolId(Part part, string role, string ns = "user.sym")
    {
        ArgumentNullException.ThrowIfNull(part);
        var slug = PartStarts.Slug(part.Mpn).Replace('+', '-');
        var name = slug.Length == 0 ? "symbol" : slug;
        return SymbolRef.Parse($"{ns}/{name}{(role is "symbol" ? string.Empty : "." + role)}");
    }

    /// <summary>
    /// The id a new own symbol of <paramref name="role"/> takes: <see cref="OwnSymbolId"/>, with <c>-2</c>, <c>-3</c>…
    /// when the draft, the project or a library already holds that id - two parts with the same number never write one
    /// file, so saving one never redraws the other.
    /// </summary>
    public static SymbolRef FreeSymbolId(ComponentDraft draft, string role, ISymbolLookup lookup, string ns = "user.sym")
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(lookup);
        var first = OwnSymbolId(draft.Part, role, ns);
        for (var i = 1; ; i++)
        {
            var id = i == 1 ? first : SymbolRef.Parse(first.Value + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!draft.Symbols.ContainsKey(id) && lookup.Find(id) is null)
            {
                return id;
            }
        }
    }

    /// <summary>
    /// Save as / Duplicate (PE-03): the copy <paramref name="copy"/> draws with its own copies of the drawings the
    /// original drew itself (<paramref name="functions"/> that may be drawn on, saved or not), under ids of the copy; a
    /// shared or read-only drawing stays shared (D-86). Without this the copy would draw with the original's own symbols
    /// and an edit of one would redraw the other.
    /// </summary>
    public static ComponentDraft OwnCopies(Part copy, IEnumerable<ComponentFunction> functions, ISymbolLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(lookup);
        var draft = new ComponentDraft(copy);
        var ids = new Dictionary<SymbolRef, SymbolRef>();
        foreach (var function in functions.Where(f => f.CanDraw))
        {
            if (function.Symbol is { } symbol && !ids.ContainsKey(function.SymbolId))
            {
                var id = FreeSymbolId(draft, function.Role, lookup);
                ids[function.SymbolId] = id;
                draft = draft.WithSymbol(symbol with { Id = id, Revision = 1, SourceLibrary = null, Palette = false });
            }
        }

        return draft.WithPart(copy with { Functions = [.. copy.Functions.Select(m => ids.TryGetValue(m.Symbol, out var id) ? m with { Symbol = id } : m)] });
    }

    /// <summary>Draw a new one (K-02): an empty own symbol and a role that uses it, no pins mapped yet.</summary>
    public static IPartEdit DrawNew(string role, SymbolRef id, string name) =>
        new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepAddFunction, role), d =>
        {
            var symbol = new LibrarySymbol
            {
                Id = id,
                Category = d.Part.Group,
                Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", name)]),
            };
            return WithMap(d.WithSymbol(symbol), new PartFunction { Id = role, Type = FunctionTypes.BlackBox, Symbol = id });
        });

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

    /// <summary>*Edit a copy for this part* (D-86, K-03): the shared or read-only drawing copied under the part's own id,
    /// the map kept, in one step.</summary>
    public static IPartEdit CopyForThisPart(ComponentFunction function, SymbolRef copyId)
    {
        ArgumentNullException.ThrowIfNull(function);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepCopySymbol, function.SymbolId.Value), d =>
        {
            if (function.Symbol is not { } shared)
            {
                return d;
            }

            var copy = shared with { Id = copyId, Revision = 1, SourceLibrary = null, Palette = false };
            var map = function.Map with { Symbol = copyId };
            return WithMap(d.WithSymbol(copy), map);
        });
    }

    /// <summary>*Edit the symbol* (D-86, K-03): a writable shared drawing is taken into the draft as it is, so the tools
    /// draw on it and the save writes it for every part that maps it (the save preview names them).</summary>
    public static IPartEdit EditShared(ComponentFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepEditShared, function.SymbolId.Value), d =>
            function is { Source: DrawingSource.Shared, Symbol: { } shared } ? d.WithSymbol(shared) : d);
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
            return part.Functions.Any(m => m.Symbol == map.Symbol) ? next : next.WithoutSymbol(map.Symbol);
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
