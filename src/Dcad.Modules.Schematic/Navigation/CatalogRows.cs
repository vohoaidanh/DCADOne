// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The rows of the two selection dialogs (DL-09, DL-10), from the project and the catalog.</summary>
public static class CatalogRows
{
    /// <summary>
    /// DL-09 (SF-01's rules): every symbol of the project and the catalog, the project's copy first, except symbols with
    /// <c>Palette = false</c>; sorted by name in the UI language, then id.
    /// </summary>
    public static IReadOnlyList<CatalogRow> Symbols(ProjectDocument document, IPartCatalog catalog, ILibraryService? library = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var seen = new HashSet<SymbolRef>();
        var groups = SymbolGroups.Of(catalog);
        var items = new List<SymbolItem>();
        foreach (var symbol in document.LocalSymbols.Values.Concat(catalog.Symbols))
        {
            if (seen.Add(symbol.Id) && symbol.Palette && !groups.IsHidden(symbol.Id))
            {
                items.Add(new SymbolItem(symbol, PathOf(groups, symbol)));
            }
        }

        // P8 (ADR 0023 §2): by function type, then symbol - a block's symbols stand together (every NO contact, then the lamps).
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        string TypeName(SymbolItem i) =>
            FunctionTypes.TryFind(document, catalog, FunctionTypes.ForSymbol(i.Symbol), out var block) ? block.NameIn(language) : string.Empty;
        var shared = items.SelectMany(i => i.Symbol.Keywords).CountBy(k => k, StringComparer.OrdinalIgnoreCase).ToDictionary(StringComparer.OrdinalIgnoreCase);
        return [.. items
            .Select(i => (Item: i, Type: TypeName(i)))
            .OrderBy(x => x.Type, order).ThenBy(x => x.Item.Name, order).ThenBy(x => x.Item.Id.Value, StringComparer.Ordinal)
            .Select(x => SymbolRow(x.Item, x.Type, VariantOf(items, x.Item.Symbol), TagsOf(x.Item.Symbol, shared), document, catalog, library))];
    }

    private static CatalogRow SymbolRow(SymbolItem item, string type, string variant, string tags, ProjectDocument document, IPartCatalog catalog, ILibraryService? library)
    {
        var symbol = item.Symbol;
        var block = FunctionTypes.ForSymbol(symbol);
        var standard = StandardOf(symbol.Id);
        var (badge, source) = SourceOf(document.LocalSymbols.ContainsKey(symbol.Id), library, library?.SourceOf(symbol.Id) ?? symbol.SourceLibrary);
        return new CatalogRow(
            item.Id,
            item.Name,
            item.SecondLine,
            item.Category,
            item.Matches,
            () => [new CatalogPreview(item.Preview, item.Name)],
            () =>
            [
                new CatalogFact(SchematicStrings.FactId, item.Id.Value),
                new CatalogFact(SchematicStrings.FactFunction, type.Length > 0 ? $"{type} ({item.CategoryName})" : item.CategoryName),
                new CatalogFact(SchematicStrings.FactSymbolStandard, standard),
                new CatalogFact(SchematicStrings.FactPins, PinsText(symbol.Pins.Select(p => p.Id))),
                new CatalogFact(SchematicStrings.FactTagPrefix, TagPrefixes.For(ProductGroups.StartingWith(catalog, block) ?? ProductGroupId.Generic)),
                new CatalogFact(SchematicStrings.FactSource, source),
                new CatalogFact(SchematicStrings.FactPartAssignment, SchematicStrings.PartAssignmentLater),
                new CatalogFact(SchematicStrings.FactDimensions, SizeOf(symbol)),
            ])
        {
            CategoryName = item.CategoryName,
            Path = item.Path,
            Standard = standard == None ? string.Empty : standard,
            Columns = CatalogColumns.Symbols,
            Cells = new CatalogColumns(item.PinSummary, standard, variant, tags),
            PinCount = item.PinCount,
            Source = source,
            Badge = badge,
            BadgeTip = source,
        };
    }

    /// <summary>What an empty cell shows.</summary>
    private const string None = "—";

    /// <summary>How many pins' names a row's details list before they are cut.</summary>
    private const int NamedPins = 12;

    /// <summary>
    /// CR-39: the symbols that draw one function block are its variants - A, B, C in the order of their ids, whatever the project
    /// already holds, so a symbol keeps its letter.
    /// </summary>
    private static string VariantOf(IReadOnlyList<SymbolItem> items, LibrarySymbol symbol)
    {
        var index = symbol.Function is { } block
            ? items.Count(i => i.Symbol.Function == block && string.CompareOrdinal(i.Id.Value, symbol.Id.Value) < 0)
            : 0;
        return index < 26 ? ((char)('A' + index)).ToString() : (index + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The symbol's keywords, those fewest symbols have first: the cell is cut, and every I/O symbol says "io".</summary>
    private static string TagsOf(LibrarySymbol symbol, Dictionary<string, int> shared) =>
        symbol.Keywords.Count > 0 ? string.Join(", ", symbol.Keywords.OrderBy(k => shared[k])) : None;

    /// <summary>The standard dcad's own symbols follow (docs/16-drawing-standard.md §1); a symbol does not say one itself.</summary>
    private static string StandardOf(SymbolRef id) =>
        id.Value.StartsWith("dcad.iec/", StringComparison.Ordinal) ? "IEC 60617" : None;

    private static string PinsText(IEnumerable<string> names)
    {
        var all = names.ToList();
        return all.Count == 0
            ? "0"
            : $"{all.Count.ToString(CultureInfo.InvariantCulture)} ({string.Join(", ", all.Take(NamedPins))}{(all.Count > NamedPins ? ", …" : string.Empty)})";
    }

    /// <summary>The size on the page of what is drawn, pins included.</summary>
    private static string SizeOf(LibrarySymbol symbol)
    {
        var points = symbol.Graphics.Select(PrimitiveGeometry.Bounds).OfType<Rect2>()
            .SelectMany(b => new Point2[] { new(b.MinX, b.MinY), new(b.MaxX, b.MaxY) })
            .Concat(symbol.Pins.Select(p => p.Position))
            .ToList();
        return points.Count == 0
            ? None
            : string.Create(CultureInfo.InvariantCulture, $"{points.Max(p => p.X) - points.Min(p => p.X):0.#} × {points.Max(p => p.Y) - points.Min(p => p.Y):0.#} mm");
    }

    /// <summary>
    /// DL-10 (LB-10's row): the parts a device can be made of - the project's and the catalog's, one row per id in
    /// <see cref="PartResolver"/>'s priority. Non-device categories are left out. <paramref name="library"/> names the
    /// source of each.
    /// </summary>
    public static IReadOnlyList<CatalogRow> Parts(ProjectDocument document, IPartCatalog catalog, ILibraryService? library = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var seen = new HashSet<PartId>();
        var rows = new List<CatalogRow>();
        foreach (var part in document.LocalParts.Values.OrderBy(p => p.Id)
                     .Concat(catalog.Parts.OrderBy(p => p.Id)))
        {
            if (!PartKinds.IsDevice(part) || !seen.Add(part.Id))
            {
                continue;
            }

            var roles = SymbolResolver.Roles(document, catalog, part);
            var (badge, source) = SourceOf(document.LocalParts.ContainsKey(part.Id), library, library?.SourceOf(part.Id) ?? part.SourceLibrary);
            var maker = string.IsNullOrWhiteSpace(part.Manufacturer) ? None : part.Manufacturer;
            var pins = PartPins.Enumerate(part).Select(p => p.Pin).ToList();
            rows.Add(new CatalogRow(
                part.Id,
                string.IsNullOrWhiteSpace(part.Mpn) ? part.Id.Value : part.Mpn,
                part.Description,
                part.Group.Value,
                term => PartItem.Matches(part, term),
                () => Previews(document, catalog, part, roles),
                () =>
                [
                    new CatalogFact(SchematicStrings.FactPartNo, part.Mpn),
                    new CatalogFact(SchematicStrings.FactMaker, maker),
                    new CatalogFact(SchematicStrings.FactDescription, part.Description),
                    new CatalogFact(SchematicStrings.FactCategory, CategoryNames.Of(catalog, part.Group)),
                    new CatalogFact(SchematicStrings.FactPins, PinsText(pins)),
                    new CatalogFact(SchematicStrings.FactPieces, roles.Count > 0 ? string.Join(", ", roles) : None),
                    new CatalogFact(SchematicStrings.FactTagPrefix, TagPrefixes.For(part)),
                    new CatalogFact(SchematicStrings.FactSource, source),
                    new CatalogFact(SchematicStrings.FactId, part.Id.Value),
                ])
            {
                CategoryName = CategoryNames.Of(catalog, part.Group),
                Path = PathOf(catalog, part.Group),
                Columns = CatalogColumns.Parts,
                Cells = new CatalogColumns(
                    pins.Count == 1 ? SchematicStrings.SymbolsPin : SchematicStrings.Format(SchematicStrings.SymbolsPins, pins.Count.ToString(CultureInfo.InvariantCulture)),
                    maker,
                    Math.Max(1, roles.Count).ToString(CultureInfo.InvariantCulture),
                    source),
                PinCount = pins.Count,
                Source = source,
                Badge = badge,
                BadgeTip = source,
            });
        }

        return rows;
    }

    /// <summary>CR-40: the groups a symbol is listed in, the top one first.</summary>
    private static List<CatalogLevel> PathOf(SymbolGroups groups, LibrarySymbol symbol)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return [.. groups.Path(groups.PlaceOf(symbol).Group).Select(g => new CatalogLevel(g.Id.Value, g.NameIn(language), g.Order ?? int.MaxValue))];
    }

    /// <summary>The groups a part stands in, without the domain every device shares (Electrical).</summary>
    private static List<CatalogLevel> PathOf(IPartCatalog catalog, ProductGroupId group)
    {
        var path = ProductGroups.Path(catalog, group).Select(g => new CatalogLevel(g.Id.Value, CategoryNames.Of(catalog, g.Id))).ToList();
        return path.Count switch
        {
            0 => [new CatalogLevel(group.Value, CategoryNames.Of(catalog, group))],
            1 => path,
            _ => path[1..],
        };
    }

    /// <summary>What placing the part draws, piece by piece; a part with no role draws the generated box.</summary>
    private static IReadOnlyList<CatalogPreview> Previews(ProjectDocument document, IPartCatalog catalog, Part part, IReadOnlyList<string> roles) =>
        roles.Count > 0
            ? [.. roles.Select(role => new CatalogPreview(SymbolResolver.Find(document, catalog, part, role), role))]
            : [new CatalogPreview(new DefaultSymbolGenerator().Generate(part, [.. PartPins.Enumerate(part)]), part.Mpn)];

    /// <summary>LB-10's badge and the source's name: <c>P</c> for the project, a user library's first letter, nothing for
    /// the bundled library.</summary>
    private static (string Badge, string Source) SourceOf(bool inProject, ILibraryService? library, string? sourceId)
    {
        if (inProject)
        {
            return ("P", SchematicStrings.SourceProject);
        }

        return library?.Sources.FirstOrDefault(s => s.Id == sourceId) switch
        {
            { Kind: LibrarySourceKind.User, Name.Length: > 0 } user => (user.Name[..1].ToUpperInvariant(), user.Name),
            { } bundled => (string.Empty, bundled.Name),
            null => (string.Empty, sourceId ?? SchematicStrings.SourceBuiltIn),
        };
    }
}
