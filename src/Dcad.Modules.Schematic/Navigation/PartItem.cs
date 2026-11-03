// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>One row of the Parts tab, with the symbol its hover preview shows.</summary>
public sealed class PartItem(Part part, ProjectDocument document, IPartCatalog catalog)
{
    private readonly Lazy<SymbolDef?> _preview = new(() => Drawing(part, document, catalog));

    public Part Part { get; } = part;

    public PartId Id => Part.Id;

    public string Mpn => Part.Mpn;

    public string Description => Part.Description;

    /// <summary>What placing it draws: its first role, else the generated symbol.</summary>
    public SymbolDef? Preview => _preview.Value;

    public bool Matches(string term) => Matches(Part, term);

    /// <summary>What a part search looks at.</summary>
    public static bool Matches(Part part, string term)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(term);
        return part.Id.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
               || part.Mpn.Contains(term, StringComparison.OrdinalIgnoreCase)
               || part.Manufacturer.Contains(term, StringComparison.OrdinalIgnoreCase)
               || part.Description.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private static SymbolDef? Drawing(Part part, ProjectDocument document, IPartCatalog catalog)
    {
        var roles = SymbolResolver.Roles(document, catalog, part);
        return roles.Count > 0
            ? SymbolResolver.Find(document, catalog, part, roles[0])
            : new DefaultSymbolGenerator().Generate(part, [.. PartPins.Enumerate(part, 0)]);
    }
}
