// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Catalog;

/// <summary>What one node of the tree shows: a source (or all of them) and, under it, one category.</summary>
public sealed record LibraryScope(string? SourceId, string? Category)
{
    public static LibraryScope All { get; } = new(null, null);

    public string Key => string.Concat(SourceId, "|", Category);

    /// <summary><c>All libraries</c> lists the copies that win; a source lists every copy it holds, hidden ones too.</summary>
    public bool Includes(LibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return (SourceId is null ? !entry.IsShadowed : entry.SourceId == SourceId) && (Category is null || entry.Groups.Any(g => g.Id == Category));
    }
}

/// <summary>One node: its scope, label, count, the source it belongs to (null for All) and its categories.</summary>
/// <param name="Groups">A library's: how many groups its items stand in.</param>
/// <param name="Placed">A symbol group's: how many symbols in it a library of the user's put there.</param>
/// <param name="IsOwn">A symbol group that dcad does not have.</param>
public sealed record TreeNodeData(LibraryScope Scope, string Label, int Count, LibrarySourceInfo? Source, IReadOnlyList<TreeNodeData> Children,
    int Groups = 0, int Placed = 0, bool IsOwn = false);

/// <summary>CR-41: the left pane's two lists - the libraries, and the groups of the one chosen (D-67 had them in one tree).</summary>
public static class LibraryTree
{
    /// <summary>All libraries, the project, each library; the count is what it holds.</summary>
    public static IReadOnlyList<TreeNodeData> Libraries(LibraryIndex index, EntryKind kind)
    {
        ArgumentNullException.ThrowIfNull(index);
        var entries = index.Of(kind);
        var nodes = new List<TreeNodeData> { Node(LibraryScope.All, LibraryStrings.AllLibraries, null, entries.Where(e => !e.IsShadowed)) };
        foreach (var source in index.Sources)
        {
            var held = entries.Where(e => e.SourceId == source.Id).ToList();
            if (held.Count > 0 || source.Role is not (SourceRole.Project or SourceRole.BuiltIn))
            {
                nodes.Add(Node(new LibraryScope(source.Id, null), source.Name, source, held));
            }
        }

        return nodes;

        static TreeNodeData Node(LibraryScope scope, string label, LibrarySourceInfo? source, IEnumerable<LibraryEntry> held)
        {
            var list = held.ToList();
            return new TreeNodeData(scope, label, list.Count, source, [], list.Select(e => e.Category).Distinct().Count());
        }
    }

    /// <summary>Every item of the library, then its groups; with <paramref name="withEmpty"/> also the symbol groups nothing stands in
    /// (while they are arranged). A group dcad does not have is listed empty too, so one just made is in sight (CR-44).</summary>
    public static IReadOnlyList<TreeNodeData> Groups(LibraryIndex index, EntryKind kind, string? sourceId, bool withEmpty = false)
    {
        ArgumentNullException.ThrowIfNull(index);
        var scope = new LibraryScope(sourceId, null);
        var entries = index.Of(kind).Where(scope.Includes).ToList();
        var all = new TreeNodeData(scope, kind == EntryKind.Part ? LibraryStrings.AllParts : LibraryStrings.AllSymbols, entries.Count, null, []);
        var paths = entries.Select(e => e.Groups);
        if (kind == EntryKind.Symbol)
        {
            var own = index.Sources.FirstOrDefault(s => s.Id == sourceId)?.IsReadOnly != true;
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            paths = paths.Concat(index.Arrangement.All.Keys.Where(g => g != SymbolGroups.Other && (withEmpty || (own && !index.ByDcad.All.ContainsKey(g)))).Select(g => (IReadOnlyList<EntryGroup>)
                [.. index.Arrangement.Path(g).Select(step => new EntryGroup(step.Id.Value, step.NameIn(language), step.Order ?? int.MaxValue))]));
        }

        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        return [all, .. Under(paths.ToList(), 0)];

        IReadOnlyList<TreeNodeData> Under(List<IReadOnlyList<EntryGroup>> under, int depth) =>
        [
            .. under.Where(p => p.Count > depth).GroupBy(p => p[depth].Id)
                .Select(g => (g.First()[depth].Name, g.First()[depth].Order, g.Key, Paths: g.ToList()))
                .OrderBy(g => g.Order).ThenBy(g => g.Name, order)
                .Select(g =>
                {
                    var held = entries.Where(e => e.Groups.Any(x => x.Id == g.Key)).ToList();
                    return new TreeNodeData(scope with { Category = g.Key }, g.Name, held.Count, null, Under(g.Paths, depth + 1), Placed: held.Count(e => e.PlacedBy is not null),
                        IsOwn: kind == EntryKind.Symbol && SymbolGroupId.TryParse(g.Key, out var id) && !index.ByDcad.All.ContainsKey(id));
                }),
        ];
    }
}
