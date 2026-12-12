// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// What taking a library symbol in hand creates (SF-03, SF-04): the template that claims the symbol, else the symbol's
/// plain part, and with a value the template's derived part. Nothing here writes to the document; the placing tool adds
/// <see cref="SetupCommands"/> to the one <see cref="Transaction"/> of a click.
/// </summary>
public sealed class SymbolPlacement
{
    private SymbolPlacement(SymbolRef symbol, LibrarySymbol librarySymbol, Part template, Part part, string value, IReadOnlyList<string> roles)
    {
        Symbol = symbol;
        LibrarySymbol = librarySymbol;
        Template = template;
        Part = part;
        Value = value;
        Roles = roles;
    }

    public SymbolRef Symbol { get; }

    public LibrarySymbol LibrarySymbol { get; }

    /// <summary>The part that claims the symbol (a template), or the symbol's plain part.</summary>
    public Part Template { get; }

    /// <summary>What a new device gets: <see cref="Template"/>, or its derived part for <see cref="Value"/>.</summary>
    public Part Part { get; }

    /// <summary>The normalized value ("20", "4.7k"); empty = none.</summary>
    public string Value { get; }

    /// <summary>The part's roles, the one that draws <see cref="Symbol"/> first.</summary>
    public IReadOnlyList<string> Roles { get; }

    /// <summary>The role <see cref="Symbol"/> draws.</summary>
    public string Role => Roles[0];

    /// <summary>True when the template asks for a value (SF-04).</summary>
    public bool TakesValue => Template.Template?.ValueAttribute is not null;

    /// <summary>The base unit of the template's quantity (CR-19), shown beside the value box; null for a plain number.</summary>
    public string? Unit => PartTemplates.QuantityOf(Template).BaseUnit is { Length: > 0 } unit ? unit : null;

    public IReadOnlyList<string> Presets => Template.Template?.Presets ?? [];

    /// <summary>The value in its display form ("20 A"); empty without one.</summary>
    public string DisplayValue => Value.Length == 0 ? string.Empty : PartTemplates.DisplayValue(Part, Template);

    /// <summary>
    /// Resolves <paramref name="symbol"/> with the value the user typed (empty or null = none). False with a message when the
    /// symbol is unknown (empty message), the value is not one, or its derived id is taken by an unrelated part.
    /// </summary>
    public static bool TryCreate(ProjectDocument document, IPartCatalog catalog, SymbolRef symbol, string? valueText, [NotNullWhen(true)] out SymbolPlacement? placement, out string error)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        placement = null;
        error = string.Empty;
        if (!SymbolResolver.TryResolveLibrary(document, catalog, symbol, out var librarySymbol))
        {
            return false;
        }

        var template = PartTemplates.DefaultFor(symbol, document, catalog) ?? PartTemplates.Plain(librarySymbol, catalog);
        var value = string.Empty;
        var typed = valueText?.Trim() ?? string.Empty;
        if (typed.Length > 0 && !PartTemplates.TryNormalizeValue(template, typed, out value, out error))
        {
            return false;
        }

        var part = value.Length == 0 ? template : PartTemplates.Derive(template, value);
        if (value.Length > 0 && Existing(document, catalog, part.Id) is { } taken && taken != part && taken.DerivedFrom != template.Id)
        {
            error = $"{part.Id} exists and is not derived from {template.Id}.";
            return false;
        }

        placement = new SymbolPlacement(symbol, librarySymbol, template, part, value, RolesOf(document, catalog, part, symbol));
        return true;
    }

    /// <summary>A real part in place of the template (SF-07): what the Tool tab's Part combo chooses. Null when the symbol is unknown.</summary>
    public static SymbolPlacement? ForPart(ProjectDocument document, IPartCatalog catalog, SymbolRef symbol, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        return SymbolResolver.TryResolveLibrary(document, catalog, symbol, out var librarySymbol)
            ? new SymbolPlacement(symbol, librarySymbol, part, part, string.Empty, RolesOf(document, catalog, part, symbol))
            : null;
    }

    private static List<string> RolesOf(ProjectDocument document, IPartCatalog catalog, Part part, SymbolRef symbol)
    {
        var maps = PartFunctions.Of(document, catalog, part);
        var own = maps.FirstOrDefault(m => SymbolResolver.SymbolOf(document, catalog, m) == symbol)?.Id ?? (maps.Count > 0 ? maps[0].Id : "symbol");
        var roles = new List<string> { own };
        roles.AddRange(maps.Select(m => m.Id).Where(r => r != own));
        return roles;
    }

    /// <summary>The commands a click needs before it adds the device: the part, when the project and the library lack it.</summary>
    public IReadOnlyList<IDocumentCommand> SetupCommands(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return Existing(document, catalog, Part.Id) is null ? [new AddLocalPart(Part)] : [];
    }

    /// <summary>What a role draws: the part's map onto the library symbol.</summary>
    public SymbolDef? Drawing(ProjectDocument document, IPartCatalog catalog, string? role) =>
        SymbolResolver.Find(document, catalog, Part, role ?? Role);

    private static Part? Existing(ProjectDocument document, IPartCatalog catalog, PartId id) =>
        document.LocalParts.TryGetValue(id, out var local) ? local : catalog.TryGetPart(id, out var known) ? known : null;
}
