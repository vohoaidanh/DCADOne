// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.Catalog;

/// <summary>What a row or a function draws: a symbol as itself, a part as one of its roles (the generated box without one).</summary>
public static class Previews
{
    public static SymbolDef Of(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return new SymbolDef
        {
            Id = symbol.Id.Value,
            Graphics = symbol.Graphics,
            PinAnchors = ValueList.From(symbol.Pins.Select(p => new SymbolPinAnchor(new LocalPinRef("P", p.Id), p.Position, p.Outward))),
            Anchors = symbol.Anchors,
        };
    }

    /// <summary>The part's first role, else the generated box.</summary>
    public static SymbolDef? Of(Part part, ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(part);
        var roles = SymbolResolver.Roles(document, catalog, part);
        return roles.Count > 0 ? SymbolResolver.Find(document, catalog, part, roles[0]) : Generated(part);
    }

    public static SymbolDef Generated(Part part) => new DefaultSymbolGenerator().Generate(part, [.. PartPins.Enumerate(part, 0)]);
}
