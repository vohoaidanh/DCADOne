// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Catalog;

/// <summary>
/// Every part and symbol the user can see, by source (LB-01 order: this project › user libraries › bundled › built-in),
/// built from <see cref="ILibraryService"/> and the open project. Plain C#, rebuilt when the libraries or the project's
/// own parts change; it never changes itself.
/// </summary>
public sealed class LibraryIndex
{
    public const string ProjectId = "@project";

    public const string BuiltInId = "@builtin";

    private readonly Dictionary<string, LibrarySourceInfo> _sources;

    private readonly IPartCatalog _catalog;

    private readonly IReadOnlyDictionary<SymbolRef, string> _variants;

    private LibraryIndex(IReadOnlyList<LibrarySourceInfo> sources, IReadOnlyList<LibraryEntry> parts, IReadOnlyList<LibraryEntry> symbols, IPartCatalog catalog, SymbolGroups arrangement,
        SymbolGroups byDcad, IReadOnlyDictionary<SymbolRef, string> variants)
    {
        ByDcad = byDcad;
        _variants = variants;
        _catalog = catalog;
        Arrangement = arrangement;
        Sources = sources;
        Parts = parts;
        Symbols = symbols;
        _sources = sources.ToDictionary(s => s.Id, StringComparer.Ordinal);
    }

    public static LibraryIndex Empty { get; } = new([], [], [], InMemoryPartCatalog.Empty, SymbolGroups.Of(InMemoryPartCatalog.Empty), SymbolGroups.Of(InMemoryPartCatalog.Empty),
        new Dictionary<SymbolRef, string>());

    public IReadOnlyList<LibrarySourceInfo> Sources { get; }

    public IReadOnlyList<LibraryEntry> Parts { get; }

    public IReadOnlyList<LibraryEntry> Symbols { get; }

    /// <summary>CR-40: the groups the symbols are listed in.</summary>
    public SymbolGroups Arrangement { get; }

    /// <summary>CR-42: the groups as dcad's own library has them, whatever the user's libraries change.</summary>
    public SymbolGroups ByDcad { get; }

    /// <summary>CR-41: the symbols listed by another arrangement (one being changed), everything else as it is.</summary>
    public LibraryIndex Arranged(SymbolGroups arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return new LibraryIndex(Sources, Parts, [.. Symbols.Select(s => SymbolEntry(_catalog, arrangement, ByDcad, _variants, Sources, s.Symbol!, s.SourceId, s.HiddenBy, language))], _catalog, arrangement, ByDcad, _variants);
    }

    public IReadOnlyList<LibraryEntry> Of(EntryKind kind) => kind == EntryKind.Part ? Parts : Symbols;

    public LibrarySourceInfo? Source(string id) => _sources.GetValueOrDefault(id);

    public string SourceName(string id) => Source(id)?.Name ?? id;

    /// <summary>The name of a list group (<see cref="LibraryEntry.Category"/>): an entry's of that group, else a product group's.</summary>
    public string CategoryName(string category) =>
        Parts.Concat(Symbols).SelectMany(e => e.Groups).FirstOrDefault(g => g.Id == category)?.Name
        ?? (ProductGroupId.TryParse(category, out var group) ? CategoryNames.Of(_catalog, group) : category);

    public static LibraryIndex Build(ILibraryService library, ProjectDocument? project)
    {
        ArgumentNullException.ThrowIfNull(library);
        var sources = new List<LibrarySourceInfo>();
        if (project is not null)
        {
            sources.Add(new LibrarySourceInfo(ProjectId, LibraryStrings.ThisProject, "P", SourceRole.Project, IsReadOnly: false, IsMissing: false));
        }

        foreach (var source in library.Sources)
        {
            var user = source.Kind == LibrarySourceKind.User;
            sources.Add(new LibrarySourceInfo(
                source.Id,
                source.Name,
                user && source.Name.Length > 0 ? source.Name[..1].ToUpperInvariant() : string.Empty,
                user ? SourceRole.User : SourceRole.Bundled,
                source.ReadOnly || !user,
                source.Missing,
                user ? ChangesOf(library.SymbolGroupsOf(source.Id)) : 0));
        }

        sources.Add(new LibrarySourceInfo(BuiltInId, LibraryStrings.BuiltIn, string.Empty, SourceRole.BuiltIn, IsReadOnly: true, IsMissing: false));
        var bundled = sources.FirstOrDefault(s => s.Role == SourceRole.Bundled)?.Id ?? BuiltInId;

        var localParts = project?.LocalParts ?? ValueDictionary<PartId, Part>.Empty;
        var parts = new List<LibraryEntry>();
        foreach (var part in localParts.Values.OrderBy(p => p.Id.Value, NaturalOrder.Instance))
        {
            parts.Add(PartEntry(library.Catalog, part, ProjectId, hiddenBy: null));
        }

        var inCatalog = new HashSet<PartId>();
        foreach (var part in library.Catalog.Parts.OrderBy(p => p.Id.Value, NaturalOrder.Instance))
        {
            inCatalog.Add(part.Id);
            var winner = library.SourceOf(part.Id) ?? part.SourceLibrary ?? bundled;
            var hidden = localParts.ContainsKey(part.Id) ? ProjectId : null;
            parts.Add(PartEntry(library.Catalog, part, winner, hidden));
            foreach (var holder in library.SourcesHaving(part.Id))
            {
                if (holder != winner)
                {
                    parts.Add(PartEntry(library.Catalog, part, holder, hidden ?? winner));
                }
            }
        }

        var localSymbols = project?.LocalSymbols ?? ValueDictionary<SymbolRef, LibrarySymbol>.Empty;
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var arrangement = SymbolGroups.Of(library.Catalog);
        var byDcad = new SymbolGroups([library.SymbolGroupsOf(bundled) with { SourceLibrary = bundled }]);
        var variants = SymbolFacts.Variants(localSymbols.Values.Concat(library.Catalog.Symbols));
        var symbols = new List<LibraryEntry>();
        foreach (var symbol in localSymbols.Values.OrderBy(s => s.Id))
        {
            symbols.Add(SymbolEntry(library.Catalog, arrangement, byDcad, variants, sources, symbol, ProjectId, hiddenBy: null, language));
        }

        foreach (var symbol in library.Catalog.Symbols.OrderBy(s => s.Id))
        {
            var winner = library.SourceOf(symbol.Id) ?? symbol.SourceLibrary ?? bundled;
            symbols.Add(SymbolEntry(library.Catalog, arrangement, byDcad, variants, sources, symbol, winner, localSymbols.ContainsKey(symbol.Id) ? ProjectId : null, language));
        }

        return new LibraryIndex(sources, parts, symbols, library.Catalog, arrangement, byDcad, variants);
    }

    /// <summary>The entries of a library's <c>symbol-groups.json</c>.</summary>
    private static int ChangesOf(SymbolGroupLayer layer) => layer.Groups.Count + layer.Functions.Count + layer.Symbols.Count + layer.Hidden.Count;

    public static EntryStatus StatusOf(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Completeness switch
        {
            Completeness.Complete or Completeness.Verified => EntryStatus.Complete,
            Completeness.Partial => EntryStatus.Partial,
            _ => EntryStatus.Draft,
        };
    }

    private static LibraryEntry PartEntry(IPartCatalog catalog, Part part, string source, string? hiddenBy)
    {
        var value = DeviceProperties.Display(catalog, part);
        IReadOnlyList<string> drawnBy = [.. SymbolResolver.References(catalog, part).Select(s => s.Value).Distinct(StringComparer.Ordinal)];
        return new LibraryEntry
        {
            Kind = EntryKind.Part,
            Id = part.Id.Value,
            SourceId = source,
            Title = string.IsNullOrWhiteSpace(part.Mpn) ? part.Id.Value : part.Mpn,
            Maker = part.Manufacturer,
            Description = part.Description,
            Groups = [new EntryGroup(part.Group.Value, CategoryNames.Of(catalog, part.Group))],
            Pins = PartPins.Fixed(part).Count(),
            Value = value,
            Revision = part.Revision,
            Status = StatusOf(part),
            HiddenBy = hiddenBy,
            Part = part,
            TagPrefix = TagPrefixes.For(catalog, part),
            DrawnBy = drawnBy,
            Text = Lower(
                part.Id.Value, part.Mpn, part.Manufacturer, part.Description, part.Group.Value, CategoryNames.Of(catalog, part.Group), value,
                string.Join(' ', PartAttributes.StoredValues(part)), string.Join(' ', drawnBy)),
        };
    }

    private static LibraryEntry SymbolEntry(
        IPartCatalog catalog, SymbolGroups arrangement, SymbolGroups byDcad, IReadOnlyDictionary<SymbolRef, string> variants, IReadOnlyList<LibrarySourceInfo> sources, LibrarySymbol symbol, string source, string? hiddenBy, string language)
    {
        var place = arrangement.PlaceOf(symbol);
        var type = FunctionTypes.ForSymbol(symbol);
        var placedBy = sources.Any(s => s.Id == place.Source && s.Role == SourceRole.User) ? place.Source : null;
        var before = placedBy is null ? null : byDcad.PlaceOf(symbol);
        var function = FunctionTypes.Find(catalog, type)?.NameIn(language) ?? string.Empty;
        IReadOnlyList<EntryGroup> groups = [.. arrangement.Path(place.Group)
            .Select(g => new EntryGroup(g.Id.Value, g.NameIn(language), g.Order ?? int.MaxValue))];
        return new LibraryEntry
        {
            Kind = EntryKind.Symbol,
            Id = symbol.Id.Value,
            SourceId = source,
            Title = symbol.DisplayName(language),
            Description = symbol.Description,
            Groups = groups,
            Pins = symbol.Pins.Count,
            Revision = symbol.Revision,
            Status = EntryStatus.Complete,
            HiddenBy = hiddenBy,
            Symbol = symbol,
            FunctionName = function,
            PlacedBy = placedBy,
            MovedFrom = before is { Source: not null } && before.Group != place.Group ? byDcad.All[before.Group].NameIn(language) : null,
            TagPrefix = TagPrefixes.For(catalog, type),
            Variant = variants.GetValueOrDefault(symbol.Id) ?? string.Empty,
            IsHiddenInInsert = arrangement.IsHidden(symbol.Id),
            Text = Lower(
                symbol.Id.Value, symbol.Description, function, string.Join(' ', symbol.Names.Values), string.Join(' ', symbol.Keywords),
                string.Join(' ', groups.Select(g => g.Id)), string.Join(' ', groups.Select(g => g.Name))),
        };
    }

    private static string Lower(params string[] parts) => string.Join(' ', parts).ToLowerInvariant();
}
