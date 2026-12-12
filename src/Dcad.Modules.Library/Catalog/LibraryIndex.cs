// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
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

    private LibraryIndex(IReadOnlyList<LibrarySourceInfo> sources, IReadOnlyList<LibraryEntry> parts, IReadOnlyList<LibraryEntry> symbols, IPartCatalog catalog)
    {
        _catalog = catalog;
        Sources = sources;
        Parts = parts;
        Symbols = symbols;
        _sources = sources.ToDictionary(s => s.Id, StringComparer.Ordinal);
    }

    public static LibraryIndex Empty { get; } = new([], [], [], InMemoryPartCatalog.Empty);

    public IReadOnlyList<LibrarySourceInfo> Sources { get; }

    public IReadOnlyList<LibraryEntry> Parts { get; }

    public IReadOnlyList<LibraryEntry> Symbols { get; }

    public IReadOnlyList<LibraryEntry> Of(EntryKind kind) => kind == EntryKind.Part ? Parts : Symbols;

    public LibrarySourceInfo? Source(string id) => _sources.GetValueOrDefault(id);

    public string SourceName(string id) => Source(id)?.Name ?? id;

    /// <summary>The name of a list group (<see cref="LibraryEntry.Category"/>): an entry's of that group, else a product group's.</summary>
    public string CategoryName(string category) =>
        Parts.Concat(Symbols).FirstOrDefault(e => e.Category == category)?.CategoryName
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
                source.Missing));
        }

        sources.Add(new LibrarySourceInfo(BuiltInId, LibraryStrings.BuiltIn, string.Empty, SourceRole.BuiltIn, IsReadOnly: true, IsMissing: false));
        var bundled = sources.FirstOrDefault(s => s.Role == SourceRole.Bundled)?.Id ?? BuiltInId;

        var localParts = project?.LocalParts ?? ValueDictionary<PartId, Part>.Empty;
        var parts = new List<LibraryEntry>();
        foreach (var part in localParts.Values.OrderBy(p => p.Id))
        {
            parts.Add(PartEntry(library.Catalog, part, ProjectId, hiddenBy: null));
        }

        var inCatalog = new HashSet<PartId>();
        foreach (var part in library.Catalog.Parts.OrderBy(p => p.Id))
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

        foreach (var part in BuiltInParts.All.OrderBy(p => p.Id))
        {
            var hidden = localParts.ContainsKey(part.Id) ? ProjectId
                : inCatalog.Contains(part.Id) ? library.SourceOf(part.Id) ?? bundled
                : null;
            parts.Add(PartEntry(library.Catalog, part, BuiltInId, hidden));
        }

        var localSymbols = project?.LocalSymbols ?? ValueDictionary<SymbolRef, LibrarySymbol>.Empty;
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var symbols = new List<LibraryEntry>();
        foreach (var symbol in localSymbols.Values.OrderBy(s => s.Id))
        {
            symbols.Add(SymbolEntry(library.Catalog, symbol, ProjectId, hiddenBy: null, language));
        }

        foreach (var symbol in library.Catalog.Symbols.OrderBy(s => s.Id))
        {
            var winner = library.SourceOf(symbol.Id) ?? symbol.SourceLibrary ?? bundled;
            symbols.Add(SymbolEntry(library.Catalog, symbol, winner, localSymbols.ContainsKey(symbol.Id) ? ProjectId : null, language));
        }

        return new LibraryIndex(sources, parts, symbols, library.Catalog);
    }

    public static EntryStatus StatusOf(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Template is not null ? EntryStatus.Template
            : part.Completeness switch
            {
                Completeness.Complete or Completeness.Verified => EntryStatus.Complete,
                Completeness.Partial => EntryStatus.Partial,
                _ => EntryStatus.Draft,
            };
    }

    private static LibraryEntry PartEntry(IPartCatalog catalog, Part part, string source, string? hiddenBy)
    {
        var value = PartTemplates.DisplayValue(part);
        IReadOnlyList<string> drawnBy = [.. SymbolResolver.References(catalog, part).Select(s => s.Value).Distinct(StringComparer.Ordinal)];
        return new LibraryEntry
        {
            Kind = EntryKind.Part,
            Id = part.Id.Value,
            SourceId = source,
            Title = string.IsNullOrWhiteSpace(part.Mpn) ? part.Id.Value : part.Mpn,
            Maker = part.Manufacturer,
            Description = part.Description,
            Category = part.Group.Value,
            CategoryName = CategoryNames.Of(catalog, part.Group),
            Pins = PartPins.Fixed(part).Count(),
            Value = value,
            Revision = part.Revision,
            Status = StatusOf(part),
            HiddenBy = hiddenBy,
            Part = part,
            DrawnBy = drawnBy,
            Text = Lower(
                part.Id.Value, part.Mpn, part.Manufacturer, part.Description, part.Group.Value, CategoryNames.Of(catalog, part.Group), value,
                string.Join(' ', PartAttributes.StoredValues(part)), string.Join(' ', drawnBy)),
        };
    }

    private static LibraryEntry SymbolEntry(IPartCatalog catalog, LibrarySymbol symbol, string source, string? hiddenBy, string language) => new()
    {
        Kind = EntryKind.Symbol,
        Id = symbol.Id.Value,
        SourceId = source,
        Title = symbol.DisplayName(language),
        Description = symbol.Description,
        Category = FunctionTypes.GroupOf(catalog, symbol),
        CategoryName = CategoryNames.OfFunctionGroup(FunctionTypes.GroupOf(catalog, symbol)),
        Pins = symbol.Pins.Count,
        Revision = symbol.Revision,
        Status = EntryStatus.Complete,
        HiddenBy = hiddenBy,
        Symbol = symbol,
        Text = Lower(
            symbol.Id.Value, symbol.Description, string.Join(' ', symbol.Names.Values), string.Join(' ', symbol.Keywords),
            FunctionTypes.GroupOf(catalog, symbol), CategoryNames.OfFunctionGroup(FunctionTypes.GroupOf(catalog, symbol))),
    };

    private static string Lower(params string[] parts) => string.Join(' ', parts).ToLowerInvariant();
}
