// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.App.Tests;

/// <summary>
/// Gives a test part drawn roles the only way ADR 0020 allows: a map to a library symbol. The symbols have no pins
/// (or the graphics given), which is all these tests need.
/// </summary>
internal static class TestDrawings
{
    public static (Part Part, LibrarySymbol[] Symbols) WithRoles(Part part, params string[] roles) =>
        WithRoles(part, roles.Select(r => (r, (Primitive[])[])).ToArray());

    public static (Part Part, LibrarySymbol[] Symbols) WithRoles(Part part, params (string Role, Primitive[] Graphics)[] roles)
    {
        var symbols = roles.Select(r => new LibrarySymbol { Id = SymbolRef.Parse($"test/{part.Id.Value.Replace('/', '.')}.{r.Role}"), Graphics = [.. r.Graphics] }).ToArray();
        var maps = roles.Select((r, i) => new PartFunction { Id = r.Role, Type = FunctionTypes.BlackBox, Symbol = symbols[i].Id });
        return (part with { Functions = [.. maps] }, symbols);
    }
}
