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

/// <summary>D-67: <c>All libraries · This project · each library · Built-in</c>, each with its categories and counts. The
/// project and the built-in node only when they hold something of this kind.</summary>
public static class LibraryTree
{
    public static IReadOnlyList<TreeNodeData> Build(LibraryIndex index, EntryKind kind)
    {
        ArgumentNullException.ThrowIfNull(index);
        var entries = index.Of(kind);
        var nodes = new List<TreeNodeData> { Node(LibraryScope.All, LibraryStrings.AllLibraries, [.. entries.Where(e => !e.IsShadowed)], null) };
        foreach (var source in index.Sources)
        {
            var held = entries.Where(e => e.SourceId == source.Id).ToList();
            if (held.Count == 0 && source.Role is SourceRole.Project or SourceRole.BuiltIn)
            {
                continue;
            }

            nodes.Add(Node(new LibraryScope(source.Id, null), source.Name, held, source));
        }

        return nodes;
    }

    private static TreeNodeData Node(LibraryScope scope, string label, List<LibraryEntry> entries, LibrarySourceInfo? source)
    {
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        return new TreeNodeData(scope, label, entries.Count, source, Groups(entries, 0));

        IReadOnlyList<TreeNodeData> Groups(IEnumerable<LibraryEntry> under, int depth) =>
        [
            .. under.Where(e => e.Groups.Count > depth).GroupBy(e => e.Groups[depth].Id)
                .Select(g => (g.First().Groups[depth].Name, g.First().Groups[depth].Order, g.Key, Entries: g.ToList()))
                .OrderBy(g => g.Order).ThenBy(g => g.Name, order)
                .Select(g => new TreeNodeData(scope with { Category = g.Key }, g.Name, g.Entries.Count, source, Groups(g.Entries, depth + 1))),
        ];
    }
}
