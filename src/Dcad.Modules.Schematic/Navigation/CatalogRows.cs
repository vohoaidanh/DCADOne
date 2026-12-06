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
                var part = PartTemplates.DefaultFor(symbol.Id, document, catalog);
                var label = part is null ? null : $"{part.Mpn} · {part.Manufacturer}{(PartTemplates.IsGeneric(part) ? " ◇" : string.Empty)}";
                items.Add(new SymbolItem(symbol, CategoryNames.Of(catalog, symbol.Category ?? ProductGroupId.Generic), label));
            }
        }

        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false);
        return [.. items
            .OrderBy(i => i.Name, order).ThenBy(i => i.Id.Value, StringComparer.Ordinal)
            .Select(i => new CatalogRow(
                i.Id,
                i.Name,
                i.SecondLine,
                i.Category,
                i.Matches,
                () => [new CatalogPreview(i.Preview, i.Name)],
                () =>
                [
                    new CatalogFact(SchematicStrings.FactId, i.Id.Value),
                    new CatalogFact(SchematicStrings.FactPins, i.PinCount.ToString(CultureInfo.InvariantCulture)),
                    new CatalogFact(SchematicStrings.FactCategory, i.CategoryName),
                    new CatalogFact(SchematicStrings.FactDefaultPart, i.DefaultPart.Length > 0 ? i.DefaultPart : "—"),
                ])
            {
                Note = i.PinSummary,
                CategoryName = i.CategoryName,
            })];
    }

    /// <summary>
    /// DL-10 (LB-10's row): the parts a device can be made of - the project's, the catalog's, the built-in generic ones,
    /// one row per id in <see cref="PartResolver"/>'s priority. Non-device categories and parts with a dynamic port (they
    /// need a pin count, which New device asks for) are left out. <paramref name="library"/> names the source of each.
    /// </summary>
    /// <param name="withDynamicPins">Also the parts with a dynamic port (ground points, splices, generic devices): New
    /// device asks for their pin count; placing on a page does not, so the ribbon's Part leaves them out.</param>
    public static IReadOnlyList<CatalogRow> Parts(ProjectDocument document, IPartCatalog catalog, ILibraryService? library = null, bool withDynamicPins = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var seen = new HashSet<PartId>();
        var rows = new List<CatalogRow>();
        foreach (var part in document.LocalParts.Values.OrderBy(p => p.Id)
                     .Concat(catalog.Parts.OrderBy(p => p.Id))
                     .Concat(BuiltInParts.All.OrderBy(p => p.Id)))
        {
            if (!PartKinds.IsDevice(part) || (!withDynamicPins && PartKinds.HasDynamicPins(part)) || !seen.Add(part.Id))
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
                part.Group,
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
            : [new CatalogPreview(new DefaultSymbolGenerator().Generate(part, [.. PartPins.Enumerate(part, 0)]), part.Mpn)];

    /// <summary>LB-10's badge and the source's name: <c>P</c> for the project, a user library's first letter, nothing for
    /// the bundled library or the built-in parts.</summary>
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
