// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// CR-41: changes to how one library (the target) arranges the symbols, over what every library says. Immutable: each change
/// gives a new arrangement, so undo is the one before. The changes are kept as steps, so that saving applies them to the file as
/// it is then (<see cref="Apply"/>) and a colleague's change to another entry stays.
/// </summary>
/// <remarks>A library above the target wins whatever is written below it: ask the <c>DecidedAbove</c> members first.</remarks>
public sealed class SymbolArrangement
{
    private readonly IReadOnlyList<SymbolGroupLayer> _layers;
    private readonly IReadOnlyList<Func<SymbolGroupLayer, SymbolGroupLayer>> _steps;
    private readonly int _target;

    /// <param name="layers">One per library in use, the highest first, each with its <see cref="SymbolGroupLayer.SourceLibrary"/>.</param>
    /// <param name="target">The library the changes are for; one of <paramref name="layers"/>.</param>
    public SymbolArrangement(IReadOnlyList<SymbolGroupLayer> layers, string target)
        : this(layers, target, [])
    {
    }

    private SymbolArrangement(IReadOnlyList<SymbolGroupLayer> layers, string target, IReadOnlyList<Func<SymbolGroupLayer, SymbolGroupLayer>> steps)
    {
        ArgumentNullException.ThrowIfNull(layers);
        _layers = layers;
        _steps = steps;
        Target = target;
        _target = layers.ToList().FindIndex(l => l.SourceLibrary == target);
        if (_target < 0)
        {
            throw new ArgumentException($"The library '{target}' is not one of the layers.", nameof(target));
        }

        Layer = Apply(layers[_target]);
        Groups = With(Layer);
    }

    public string Target { get; }

    /// <summary>What the target says with the changes.</summary>
    public SymbolGroupLayer Layer { get; }

    /// <summary>The arrangement with the changes.</summary>
    public SymbolGroups Groups { get; }

    /// <summary>How many entries of the target differ from what it said.</summary>
    public int Changes
    {
        get
        {
            var was = _layers[_target];
            return Differing(was.Symbols, Layer.Symbols) + Differing(was.Functions, Layer.Functions)
                + was.Hidden.Except(Layer.Hidden).Count() + Layer.Hidden.Except(was.Hidden).Count()
                + Differing(was.Groups.ToDictionary(g => g.Id), Layer.Groups.ToDictionary(g => g.Id));
        }
    }

    /// <summary>The changes made to <paramref name="layer"/>: the target's file as it is when they are saved.</summary>
    public SymbolGroupLayer Apply(SymbolGroupLayer layer) => _steps.Aggregate(layer, (at, step) => step(at));

    /// <summary>The same changes over what the libraries say now; null when the target is gone.</summary>
    public SymbolArrangement? Over(IReadOnlyList<SymbolGroupLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        return layers.Any(l => l.SourceLibrary == Target) ? new SymbolArrangement(layers, Target, _steps) : null;
    }

    /// <summary>The library above the target that places the symbol - or, for <paramref name="wholeType"/>, its type; null when none.</summary>
    public string? PlaceDecidedAbove(LibrarySymbol symbol, bool wholeType = false)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var type = FunctionTypes.ForSymbol(symbol);
        return Above(l => Known(l.Functions, type) || (!wholeType && Known(l.Symbols, symbol.Id)));
    }

    public string? NameDecidedAbove(SymbolGroupId group, string language) =>
        Above(l => l.Groups.Any(g => g.Id == group && g.Names.TryGetValue(language, out var name) && name.Length > 0));

    public string? ParentDecidedAbove(SymbolGroupId group) => Above(l => l.Groups.Any(g => g.Id == group && (g.IsTopLevel || g.Parent is not null)));

    /// <summary>The first library other than the target that hides the symbol; null when none does.</summary>
    public string? HiddenElsewhere(SymbolRef symbol) => _layers.Where((l, i) => i != _target && l.Hidden.Contains(symbol)).FirstOrDefault()?.SourceLibrary;

    /// <summary>The target says something about the group.</summary>
    public bool IsChanged(SymbolGroupId group) => Layer.Groups.Any(g => g.Id == group);

    /// <summary>The group is the target's own: no other library knows it.</summary>
    public bool IsOwn(SymbolGroupId group) => IsChanged(group) && !_layers.Where((_, i) => i != _target).Any(l => l.Groups.Any(g => g.Id == group));

    /// <summary>How many symbols and types the target places in the group.</summary>
    public int PlacesIn(SymbolGroupId group) => Layer.Symbols.Values.Concat(Layer.Functions.Values).Count(g => g == group);

    /// <summary>The symbol in the group; no entry is kept for a symbol that stands there without one.</summary>
    public SymbolArrangement Move(LibrarySymbol symbol, SymbolGroupId group)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var id = symbol.Id;
        var without = Layer with { Symbols = Layer.Symbols.Remove(id) };
        return With(without).PlaceOf(symbol).Group == group
            ? Then(l => l with { Symbols = l.Symbols.Remove(id) })
            : Then(l => l with { Symbols = l.Symbols.SetItem(id, group) });
    }

    /// <summary>Every symbol of the type, those drawn later too; the target's own entries for <paramref name="symbols"/> of it go.</summary>
    public SymbolArrangement MoveType(FunctionTypeId type, SymbolGroupId group, IEnumerable<SymbolRef> symbols)
    {
        ValueList<SymbolRef> ids = [.. symbols];
        return Then(l => l with { Functions = l.Functions.SetItem(type, group), Symbols = l.Symbols.RemoveRange(ids) });
    }

    /// <summary>The target's entry that places the symbol taken away - its own, else its type's: the libraries below decide again.</summary>
    public SymbolArrangement Reset(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var (id, type) = (symbol.Id, FunctionTypes.ForSymbol(symbol));
        return Layer.Symbols.ContainsKey(id) ? Then(l => l with { Symbols = l.Symbols.Remove(id) }) : Then(l => l with { Functions = l.Functions.Remove(type) });
    }

    public SymbolArrangement Hide(SymbolRef symbol, bool hidden) =>
        Then(l => l with { Hidden = hidden ? [.. l.Hidden.Append(symbol).Distinct().Order()] : l.Hidden.Remove(symbol) });

    /// <summary>A group made or changed: only what <paramref name="change"/> gives (a name, the parent) is set.</summary>
    public SymbolArrangement Set(SymbolGroup change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return Then(l => l with { Groups = [.. l.Groups.Where(g => g.Id != change.Id).Append(Over(l.Groups.FirstOrDefault(g => g.Id == change.Id), change)).OrderBy(g => g.Id)] });
    }

    /// <summary>
    /// What the target says about the group taken away. When the group is its own, what it placed there goes back to the libraries
    /// below, and its groups inside stand where the group stood.
    /// </summary>
    public SymbolArrangement Remove(SymbolGroupId group)
    {
        if (!IsOwn(group))
        {
            return Then(l => l with { Groups = l.Groups.RemoveAll(g => g.Id == group) });
        }

        var parent = Groups.All[group].Parent;
        return Then(l => l with
        {
            Groups = [.. l.Groups.Where(g => g.Id != group).Select(g => g.Parent == group ? g with { Parent = parent, IsTopLevel = parent is null } : g)],
            Symbols = l.Symbols.RemoveWhere(e => e.Value == group),
            Functions = l.Functions.RemoveWhere(e => e.Value == group),
        });
    }

    private static SymbolGroup Over(SymbolGroup? was, SymbolGroup change) => was is null ? change : was with
    {
        Names = was.Names.SetItems(change.Names),
        Parent = change.IsTopLevel ? null : change.Parent ?? was.Parent,
        IsTopLevel = change.IsTopLevel || (change.Parent is null && was.IsTopLevel),
        Order = change.Order ?? was.Order,
    };

    private static int Differing<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> was, IReadOnlyDictionary<TKey, TValue> now) =>
        was.Keys.Union(now.Keys).Count(k => !was.TryGetValue(k, out var a) || !now.TryGetValue(k, out var b) || !Equals(a, b));

    private SymbolArrangement Then(Func<SymbolGroupLayer, SymbolGroupLayer> step) => new(_layers, Target, [.. _steps, step]);

    private SymbolGroups With(SymbolGroupLayer target) => new([.. _layers.Select((l, i) => i == _target ? target : l)]);

    private string? Above(Func<SymbolGroupLayer, bool> says) => _layers.Take(_target).FirstOrDefault(says)?.SourceLibrary;

    private bool Known<TKey>(ValueDictionary<TKey, SymbolGroupId> places, TKey key)
        where TKey : notnull, IComparable<TKey> =>
        places.TryGetValue(key, out var group) && Groups.All.ContainsKey(group);
}
