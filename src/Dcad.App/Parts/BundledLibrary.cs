// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.IO.Project.Library;

namespace Dcad.App.Parts;

/// <summary>
/// The library shipped with dcad (the repository's <c>library/</c> folder, copied next to the
/// executable by Dcad.App.csproj). The app loads it as the last source of <see cref="LibraryService"/>
/// (LB-01); <see cref="Load"/> reads it alone, for tests and tools. There are no built-in parts (ADR 0023 §3): splices,
/// ground points and temporary devices are devices with no part.
/// </summary>
public static class BundledLibrary
{
    public static string DefaultRoot => Path.Combine(AppContext.BaseDirectory, "library");

    /// <summary>
    /// Loads the libraries at <paramref name="roots"/> (the first wins an id), the shipped one when none is given; a missing or
    /// broken library yields an empty catalog rather than failing startup. The catalog keeps everything a library brings - parts,
    /// symbols, attribute definitions, function types, product groups and symbol groups.
    /// </summary>
    public static InMemoryPartCatalog Load(params string[] roots)
    {
        ArgumentNullException.ThrowIfNull(roots);
        var store = LibraryStore.Load(roots.Length > 0 ? roots : [DefaultRoot]);
        return new InMemoryPartCatalog(store.Parts, store.Symbols, store.AttributeDefs, store.FunctionTypes, store.ProductGroups, store.SymbolGroupLayers);
    }
}
