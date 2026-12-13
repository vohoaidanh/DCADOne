// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The rows of the two selection dialogs (DL-09, DL-10), from the project and the catalog.</summary>
public static class CatalogRows
{
    /// <summary>
    /// DL-09 (SF-01's rules): every symbol of the project and the catalog, the project's copy first, except symbols with
    /// <c>Palette = false</c>; sorted by name in the UI language, then id.
    /// </summary>
    public static IReadOnlyList<CatalogRow> Symbols(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var seen = new HashSet<SymbolRef>();
        var items = new List<SymbolItem>();
        foreach (var symbol in document.LocalSymbols.Values.Concat(catalog.Symbols))
        {
            if (seen.Add(symbol.Id) && symbol.Palette)
            {
                items.Add(new SymbolItem(symbol, FunctionTypes.GroupOf(catalog, symbol)));
            }
        }

        // P8 (ADR 0023 §2): by function type, then symbol - a block's symbols stand together (every NO contact, then the lamps).
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        string TypeName(SymbolItem i) =>
            FunctionTypes.TryFind(document, catalog, FunctionTypes.ForSymbol(i.Symbol), out var block) ? block.NameIn(language) : string.Empty;
        return [.. items
            .Select(i => (Item: i, Type: TypeName(i)))
            .OrderBy(x => x.Type, order).ThenBy(x => x.Item.Name, order).ThenBy(x => x.Item.Id.Value, StringComparer.Ordinal)
            .Select(x => (i: x.Item, x.Type))
            .Select(x => new CatalogRow(
                x.i.Id,
                x.i.Name,
                x.i.SecondLine,
                x.i.Category,
                x.i.Matches,
                () => [new CatalogPreview(x.i.Preview, x.i.Name)],
                () =>
                [
                    new CatalogFact(SchematicStrings.FactId, x.i.Id.Value),
                    new CatalogFact(SchematicStrings.FactFunction, x.Type),
                    new CatalogFact(SchematicStrings.FactPins, x.i.PinCount.ToString(CultureInfo.InvariantCulture)),
                    new CatalogFact(SchematicStrings.FactCategory, x.i.CategoryName),
                ])
            {
                Note = x.i.PinSummary,
                CategoryName = x.i.CategoryName,
            })];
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
            var (badge, source) = SourceOf(document, library, part);
            var maker = string.IsNullOrWhiteSpace(part.Manufacturer) ? string.Empty : part.Manufacturer + " · ";
            rows.Add(new CatalogRow(
                part.Id,
                string.IsNullOrWhiteSpace(part.Mpn) ? part.Id.Value : part.Mpn,
                maker + part.Description,
                part.Group.Value,
                term => PartItem.Matches(part, term),
                () => Previews(document, catalog, part, roles),
                () =>
                [
                    new CatalogFact(SchematicStrings.FactPartNo, part.Mpn),
                    new CatalogFact(SchematicStrings.FactMaker, string.IsNullOrWhiteSpace(part.Manufacturer) ? "—" : part.Manufacturer),
                    new CatalogFact(SchematicStrings.FactDescription, part.Description),
                    new CatalogFact(SchematicStrings.FactCategory, CategoryNames.Of(catalog, part.Group)),
                    new CatalogFact(SchematicStrings.FactPieces, roles.Count > 0 ? string.Join(", ", roles) : "—"),
                    new CatalogFact(SchematicStrings.FactSource, source),
                    new CatalogFact(SchematicStrings.FactId, part.Id.Value),
                ])
            {
                Note = roles.Count > 1 ? SchematicStrings.Format(SchematicStrings.PiecesCount, roles.Count) : string.Empty,
                CategoryName = CategoryNames.Of(catalog, part.Group),
                Badge = badge,
                BadgeTip = source,
            });
        }

        return rows;
    }

    /// <summary>What placing the part draws, piece by piece; a part with no role draws the generated box.</summary>
    private static IReadOnlyList<CatalogPreview> Previews(ProjectDocument document, IPartCatalog catalog, Part part, IReadOnlyList<string> roles) =>
        roles.Count > 0
            ? [.. roles.Select(role => new CatalogPreview(SymbolResolver.Find(document, catalog, part, role), role))]
            : [new CatalogPreview(new DefaultSymbolGenerator().Generate(part, [.. PartPins.Enumerate(part)]), part.Mpn)];

    /// <summary>LB-10's badge and the source's name: <c>P</c> for the project, a user library's first letter, nothing for
    /// the bundled library.</summary>
    private static (string Badge, string Source) SourceOf(ProjectDocument document, ILibraryService? library, Part part)
    {
        if (document.LocalParts.ContainsKey(part.Id))
        {
            return ("P", SchematicStrings.SourceProject);
        }

        var sourceId = library?.SourceOf(part.Id) ?? part.SourceLibrary;
        return library?.Sources.FirstOrDefault(s => s.Id == sourceId) switch
        {
            { Kind: LibrarySourceKind.User, Name.Length: > 0 } user => (user.Name[..1].ToUpperInvariant(), user.Name),
            { } bundled => (string.Empty, bundled.Name),
            null => (string.Empty, sourceId ?? SchematicStrings.SourceBuiltIn),
        };
    }
}
