// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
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
public sealed record TreeNodeData(LibraryScope Scope, string Label, int Count, LibrarySourceInfo? Source, IReadOnlyList<TreeNodeData> Children);

/// <summary>CR-41: the left pane's two lists - the libraries, and the groups of the one chosen (D-67 had them in one tree).</summary>
public static class LibraryTree
{
    /// <summary>All libraries, the project, each library; the count is what it holds.</summary>
    public static IReadOnlyList<TreeNodeData> Libraries(LibraryIndex index, EntryKind kind)
    {
        ArgumentNullException.ThrowIfNull(index);
        var entries = index.Of(kind);
        var nodes = new List<TreeNodeData> { new(LibraryScope.All, LibraryStrings.AllLibraries, entries.Count(e => !e.IsShadowed), null, []) };
        foreach (var source in index.Sources)
        {
            var held = entries.Count(e => e.SourceId == source.Id);
            if (held > 0 || source.Role is not (SourceRole.Project or SourceRole.BuiltIn))
            {
                nodes.Add(new TreeNodeData(new LibraryScope(source.Id, null), source.Name, held, source, []));
            }
        }

        return nodes;
    }

    /// <summary>Every item of the library, then its groups; with <paramref name="withEmpty"/> also the symbol groups nothing stands in
    /// (while they are arranged).</summary>
    public static IReadOnlyList<TreeNodeData> Groups(LibraryIndex index, EntryKind kind, string? sourceId, bool withEmpty = false)
    {
        ArgumentNullException.ThrowIfNull(index);
        var scope = new LibraryScope(sourceId, null);
        var entries = index.Of(kind).Where(scope.Includes).ToList();
        var all = new TreeNodeData(scope, kind == EntryKind.Part ? LibraryStrings.AllParts : LibraryStrings.AllSymbols, entries.Count, null, []);
        var paths = entries.Select(e => e.Groups);
        if (withEmpty && kind == EntryKind.Symbol)
        {
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            paths = paths.Concat(index.Arrangement.All.Keys.Where(g => g != SymbolGroups.Other).Select(g => (IReadOnlyList<EntryGroup>)
                [.. index.Arrangement.Path(g).Select(step => new EntryGroup(step.Id.Value, step.NameIn(language), step.Order ?? int.MaxValue))]));
        }

        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        return [all, .. Under(paths.ToList(), 0)];

        IReadOnlyList<TreeNodeData> Under(List<IReadOnlyList<EntryGroup>> under, int depth) =>
        [
            .. under.Where(p => p.Count > depth).GroupBy(p => p[depth].Id)
                .Select(g => (g.First()[depth].Name, g.First()[depth].Order, g.Key, Paths: g.ToList()))
                .OrderBy(g => g.Order).ThenBy(g => g.Name, order)
                .Select(g => new TreeNodeData(scope with { Category = g.Key }, g.Name, entries.Count(e => e.Groups.Any(x => x.Id == g.Key)), null, Under(g.Paths, depth + 1))),
        ];
    }
}
