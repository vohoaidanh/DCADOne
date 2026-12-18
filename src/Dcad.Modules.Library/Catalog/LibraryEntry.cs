// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Modules.Library.Catalog;

public enum EntryKind
{
    Part,
    Symbol,
}

/// <summary>LB-05's status icon: ● complete or verified, ◐ partial, ○ draft.</summary>
public enum EntryStatus
{
    Complete,
    Partial,
    Draft,
}

public enum SourceRole
{
    Project,
    User,
    Bundled,
    BuiltIn,
}

/// <summary>A group an entry is listed in, named in the UI language; groups of one node stand by order, then by name.</summary>
public sealed record EntryGroup(string Id, string Name, int Order = 0);

/// <summary>A library listed on the left: the project, a source, the built-in parts (LB-01 order).</summary>
/// <param name="GroupChanges">CR-42: what a library of the user's says about the symbol groups - groups, places, hidden symbols.</param>
public sealed record LibrarySourceInfo(string Id, string Name, string Badge, SourceRole Role, bool IsReadOnly, bool IsMissing, int GroupChanges = 0);

/// <summary>
/// One row of the Library Manager: a part or a symbol as one source holds it (LB-05: one row per id per source). A copy
/// that a source above it hides has <see cref="HiddenBy"/> set and shows the content that wins. Plain data (D-70).
/// </summary>
public sealed record LibraryEntry
{
    public required EntryKind Kind { get; init; }

    public required string Id { get; init; }

    public required string SourceId { get; init; }

    /// <summary>MPN of a part, name of a symbol in the UI language.</summary>
    public required string Title { get; init; }

    public string Maker { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// The groups the entry is listed in, the widest first: a part's product group, a symbol's groups (CR-40,
    /// <see cref="SymbolGroups"/>).
    /// </summary>
    public IReadOnlyList<EntryGroup> Groups { get; init; } = [];

    /// <summary>The group it stands in, by id.</summary>
    public string? Category => Groups.Count > 0 ? Groups[^1].Id : null;

    /// <summary>The name of <see cref="Category"/> in the UI language; empty without one.</summary>
    public string CategoryName => Groups.Count > 0 ? Groups[^1].Name : string.Empty;

    public int Pins { get; init; }

    public string Value { get; init; } = string.Empty;

    public int Revision { get; init; }

    public EntryStatus Status { get; init; }

    /// <summary>The source whose copy of this id wins, when it is not this one.</summary>
    public string? HiddenBy { get; init; }

    public Part? Part { get; init; }

    /// <summary>The ids of the symbols that draw a part's functions (its own choice, else its block's first symbol).</summary>
    public IReadOnlyList<string> DrawnBy { get; init; } = [];

    public LibrarySymbol? Symbol { get; init; }

    /// <summary>The name of the function type a symbol draws, in the UI language; empty for a part.</summary>
    public string FunctionName { get; init; } = string.Empty;

    /// <summary>CR-41: a library of the user's that says where the symbol is listed; null when it stands where dcad puts it.</summary>
    public string? PlacedBy { get; init; }

    /// <summary>CR-42: the name of the group dcad puts the symbol in, when a library of the user's puts it in another; else null.</summary>
    public string? MovedFrom { get; init; }

    /// <summary>The tag letter of a device placed with the symbol or made of the part.</summary>
    public string TagPrefix { get; init; } = string.Empty;

    /// <summary>A symbol's letter among those of its function type (<see cref="SymbolFacts.Variants"/>); empty for a part.</summary>
    public string Variant { get; init; } = string.Empty;

    /// <summary>CR-40: the Insert dialog does not offer the symbol.</summary>
    public bool IsHiddenInInsert { get; init; }

    public bool IsShadowed => HiddenBy is not null;

    /// <summary>This copy: kind, id and source.</summary>
    public string Key => string.Concat(Kind == EntryKind.Part ? "part|" : "symbol|", Id, "|", SourceId);

    /// <summary>The item whatever its copy (favourites).</summary>
    public string ItemKey => ItemKeyOf(Kind, Id);

    /// <summary>The item key of a part or symbol id, whatever its copy (favourites, recently used).</summary>
    public static string ItemKeyOf(EntryKind kind, string id) => string.Concat(kind == EntryKind.Part ? "part|" : "symbol|", id);

    /// <summary>Lower-case text every plain search term is looked for in.</summary>
    internal string Text { get; init; } = string.Empty;

}
