// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>
/// A draft that holds a symbol of its own, as the symbol editor's does and as parts saved before P9 may (a part has no
/// drawing of its own since ADR 0023, so the editor no longer makes one): the save path still writes such a symbol.
/// </summary>
internal static class OwnDrawings
{
    public static SymbolRef Id(Part part, string role)
    {
        var slug = PartStarts.Slug(part.Mpn).Replace('+', '-');
        return SymbolRef.Parse($"user.sym/{(slug.Length == 0 ? "symbol" : slug)}{(role is "symbol" ? string.Empty : "." + role)}");
    }

    public static IPartEdit New(string role, SymbolRef id, string name) =>
        new ComponentEdit("draw " + role, d => FunctionEdits.WithMap(
            d.WithSymbol(new LibrarySymbol { Id = id, Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", name)]) }),
            new PartFunction { Id = role, Type = FunctionTypes.BlackBox, Symbol = id }));

    /// <summary>The symbol editor on a new, empty symbol of the user's library - where drawing happens (P9: a part has no
    /// drawing). <paramref name="build"/> may give the symbol its first graphics.</summary>
    public static PartEditorViewModel SymbolEditor(TestHost host, string id = "user.sym/valve", Func<LibrarySymbol, LibrarySymbol>? build = null)
    {
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse(id), Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Valve")]) };
        var session = new PartEditSession(SymbolMode.Draft(build is null ? symbol : build(symbol)), new LibrarySymbolTarget(host.Library, "user.local"), isNew: true);
        return new PartEditorViewModel(host, session);
    }
}
