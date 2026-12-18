// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Library;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>One step of where a row stands in the dialog's tree (a product group, a symbol group), the widest first; steps of
/// one node stand by <paramref name="Order"/>, then by name.</summary>
public sealed record CatalogLevel(string Value, string Label, int Order = 0);

/// <summary>CR-40 d: a list above the tree.</summary>
public enum CatalogList
{
    None,
    Recent,
    Favourites,
    Project,
}

/// <summary>
/// CR-39: a node of the selection dialog's tree - every row (no <see cref="Value"/>), a group, or a step inside a group - with how
/// many rows stand under it. Its picture is its first row's, so a group a library brings has one too.
/// </summary>
public sealed partial class CatalogCategory(string? value, string label, IReadOnlyList<CatalogRow> rows, IReadOnlyList<CatalogCategory> children) : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded = value is null;

    [ObservableProperty]
    private int _count = rows.Count;

    public string? Value { get; } = value;

    public string Label { get; } = label;

    public IReadOnlyList<CatalogCategory> Children { get; } = children;

    public bool IsAll => Value is null;

    /// <summary>Which list this is; None for the tree's own nodes.</summary>
    public CatalogList List { get; init; }

    public bool IsRecent => List == CatalogList.Recent;

    public bool IsFavourites => List == CatalogList.Favourites;

    public bool IsProject => List == CatalogList.Project;

    /// <summary>The first row's drawing, for a node directly under All; null for the others (a folder, a dot).</summary>
    public SymbolDef? Picture => IsGroup && rows.Count > 0 ? rows[0].Thumbnail : null;

    public bool IsGroup { get; init; }

    public bool IsStep => !IsAll && !IsGroup && List == CatalogList.None;

    /// <summary>The node and everything under it, as the tree lists them.</summary>
    public IEnumerable<CatalogCategory> WithAll() => Children.SelectMany(c => c.WithAll()).Prepend(this);

    public override string ToString() => Label;

    /// <summary>The tree of <paramref name="rows"/>: All, then each level of the rows' paths in order.</summary>
    public static CatalogCategory Tree(IReadOnlyList<CatalogRow> rows, string all, IComparer<string> order)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new CatalogCategory(null, all, rows, Level(rows, 0, order));
    }

    private static IReadOnlyList<CatalogCategory> Level(IReadOnlyList<CatalogRow> rows, int depth, IComparer<string> order) =>
        [.. rows.Where(r => r.Path.Count > depth)
            .GroupBy(r => r.Path[depth].Value, StringComparer.Ordinal)
            .Select(g => (g.Key, g.First().Path[depth].Label, g.First().Path[depth].Order, Rows: g.ToList()))
            .OrderBy(g => g.Order).ThenBy(g => g.Label, order).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CatalogCategory(g.Key, g.Label, g.Rows, Level(g.Rows, depth + 1, order)) { IsGroup = depth == 0 })];
}

/// <summary>CR-39: a choice of the filter's Pins list: every row, or the rows with so many pins.</summary>
public sealed record CatalogPinRange(string Label, int Least, int Most)
{
    public override string ToString() => Label;
}

/// <summary>CR-39: the headings of the table's four narrow columns; the parts and the symbols have their own.</summary>
public sealed record CatalogColumns(string First, string Second, string Third, string Fourth)
{
    public static CatalogColumns Symbols => new(SchematicStrings.FactPins, SchematicStrings.ColumnStandard, SchematicStrings.ColumnVariant, SchematicStrings.ColumnTags);

    public static CatalogColumns Parts => new(SchematicStrings.FactPins, SchematicStrings.FactMaker, SchematicStrings.FactPieces, SchematicStrings.FactSource);
}
