// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core.Collections;
using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>
/// CR-40: what one library says about a group of symbols. A library may name a group another one made and give only what it
/// changes: every field left out is the lower library's.
/// </summary>
public sealed record SymbolGroup
{
    public required SymbolGroupId Id { get; init; }

    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>The group it stands in; null says nothing (see <see cref="IsTopLevel"/>).</summary>
    public SymbolGroupId? Parent { get; init; }

    /// <summary>It stands at the top, whatever a lower library says (written as the parent <c>/</c>).</summary>
    public bool IsTopLevel { get; init; }

    /// <summary>Its place among its neighbours, the smallest first; a group with none comes after them, by name.</summary>
    public int? Order { get; init; }

    public string NameIn(string language) =>
        Names.TryGetValue(language, out var name) && name.Length > 0 ? name
        : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
        : Id.Id;
}

/// <summary>CR-40: one library's <c>symbol-groups.json</c> - its groups, which types and symbols it puts in them, what it hides.</summary>
public sealed record SymbolGroupLayer
{
    public static SymbolGroupLayer Empty { get; } = new();

    /// <summary>The library it came from; not written.</summary>
    public string? SourceLibrary { get; init; }

    public ValueList<SymbolGroup> Groups { get; init; } = [];

    /// <summary>Every symbol of a function type, those drawn later too.</summary>
    public ValueDictionary<FunctionTypeId, SymbolGroupId> Functions { get; init; } = ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty;

    /// <summary>One symbol, against its type.</summary>
    public ValueDictionary<SymbolRef, SymbolGroupId> Symbols { get; init; } = ValueDictionary<SymbolRef, SymbolGroupId>.Empty;

    /// <summary>Symbols the Insert dialog does not offer.</summary>
    public ValueList<SymbolRef> Hidden { get; init; } = [];
}

/// <summary>
/// CR-40: where a symbol stands and which library says so (null: none does, it is in <see cref="SymbolGroups.Other"/>);
/// <paramref name="ByType"/> = it says so of the symbol's function type, not of the symbol.
/// </summary>
public sealed record SymbolPlace(SymbolGroupId Group, string? Source, bool ByType = false);

/// <summary>
/// CR-40 (docs/ui/schematic/items/symbol-groups.md §2): the one place that decides which group a symbol is listed in. Groups
/// are for finding only - nothing electrical reads them, and a project stores none.
/// </summary>
public sealed class SymbolGroups
{
    /// <summary>Where a symbol stands that no library places.</summary>
    public static readonly SymbolGroupId Other = SymbolGroupId.Parse("dcad/other");

    private static readonly ConditionalWeakTable<object, SymbolGroups> Cache = [];

    private readonly IReadOnlyList<SymbolGroupLayer> _layers;
    private readonly Dictionary<SymbolGroupId, SymbolGroup> _groups = [];
    private readonly HashSet<SymbolRef> _hidden;
    private readonly List<ValidationError> _problems = [];

    /// <param name="layers">What each library says, the highest-priority library first.</param>
    public SymbolGroups(IReadOnlyList<SymbolGroupLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        _layers = layers;
        _groups[Other] = new SymbolGroup
        {
            Id = Other,
            Names = ValueDictionary<string, string>.Empty.SetItem("en", "Other").SetItem("vi", "Khác"),
            Order = int.MaxValue,
        };
        foreach (var group in layers.Reverse().SelectMany(l => l.Groups))
        {
            _groups[group.Id] = _groups.TryGetValue(group.Id, out var below) ? Over(below, group) : group;
        }

        StraightenParents();
        _hidden = [.. layers.SelectMany(l => l.Hidden)];
        foreach (var target in layers.SelectMany(l => l.Functions.Values.Concat(l.Symbols.Values)).Distinct().Where(g => !_groups.ContainsKey(g)).Order())
        {
            _problems.Add(new("SYMBOL_GROUP_UNKNOWN", $"Symbols are placed in the group '{target}', which no library has; they stay where they were.", Subject(target)));
        }
    }

    /// <summary>Every group, by id.</summary>
    public IReadOnlyDictionary<SymbolGroupId, SymbolGroup> All => _groups;

    /// <summary>What does not hold together: an unknown parent, a circle, a place in an unknown group. No symbol is lost to it.</summary>
    public IReadOnlyList<ValidationError> Problems => _problems;

    /// <summary>The arrangement of the libraries <paramref name="catalog"/> holds; made once per content.</summary>
    public static SymbolGroups Of(IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Cache.GetValue(catalog.Revision, _ => new SymbolGroups(catalog.SymbolGroupLayers));
    }

    /// <summary>
    /// The highest library that places the symbol wins; inside one library its own entry goes before its type's. An entry
    /// that names an unknown group is passed over.
    /// </summary>
    public SymbolPlace PlaceOf(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var function = FunctionTypes.ForSymbol(symbol);
        foreach (var layer in _layers)
        {
            if (layer.Symbols.TryGetValue(symbol.Id, out var group) && _groups.ContainsKey(group))
            {
                return new SymbolPlace(group, layer.SourceLibrary);
            }

            if (layer.Functions.TryGetValue(function, out group) && _groups.ContainsKey(group))
            {
                return new SymbolPlace(group, layer.SourceLibrary, ByType: true);
            }
        }

        return new SymbolPlace(Other, null);
    }

    public bool IsHidden(SymbolRef symbol) => _hidden.Contains(symbol);

    /// <summary>The highest library that hides the symbol; null when none does.</summary>
    public string? HiddenBy(SymbolRef symbol) => _layers.FirstOrDefault(l => l.Hidden.Contains(symbol))?.SourceLibrary;

    /// <summary>The groups on the way to <paramref name="id"/>, the top one first, itself last; none for an unknown group.</summary>
    public IReadOnlyList<SymbolGroup> Path(SymbolGroupId id)
    {
        var path = new List<SymbolGroup>();
        for (SymbolGroupId? at = id; at is { } step && _groups.TryGetValue(step, out var group); at = group.Parent)
        {
            path.Insert(0, group);
        }

        return path;
    }

    private static SymbolGroup Over(SymbolGroup below, SymbolGroup above)
    {
        var names = below.Names;
        foreach (var (language, name) in above.Names.Where(n => n.Value.Length > 0))
        {
            names = names.SetItem(language, name);
        }

        return below with
        {
            Names = names,
            Parent = above.IsTopLevel ? null : above.Parent ?? below.Parent,
            IsTopLevel = above.IsTopLevel || (above.Parent is null && below.IsTopLevel),
            Order = above.Order ?? below.Order,
        };
    }

    private static string Subject(SymbolGroupId id) => $"symbolgroup:{id}";

    /// <summary>After it every parent exists and no group stands in itself, so a path always ends.</summary>
    private void StraightenParents()
    {
        foreach (var group in _groups.Values.Where(g => g.Parent is { } p && !_groups.ContainsKey(p)).OrderBy(g => g.Id).ToList())
        {
            _problems.Add(new("SYMBOL_GROUP_PARENT_UNKNOWN", $"Symbol group '{group.Id}' stands in '{group.Parent}', which no library has; it is shown at the top.", Subject(group.Id)));
            _groups[group.Id] = group with { Parent = null };
        }

        foreach (var group in _groups.Values.Where(InItself).OrderBy(g => g.Id).ToList())
        {
            _problems.Add(new("SYMBOL_GROUP_CYCLE", $"Symbol group '{group.Id}' stands in itself through its parents; it is shown at the top.", Subject(group.Id)));
            _groups[group.Id] = group with { Parent = null };
        }
    }

    private bool InItself(SymbolGroup group)
    {
        var seen = new HashSet<SymbolGroupId>();
        for (var at = group.Parent; at is { } step && seen.Add(step); at = _groups[step].Parent)
        {
            if (step == group.Id)
            {
                return true;
            }
        }

        return false;
    }
}
