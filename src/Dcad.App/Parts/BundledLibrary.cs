// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.IO.Project.Library;

namespace Dcad.App.Parts;

/// <summary>
/// The library shipped with dcad (the repository's <c>library/</c> folder, copied next to the
/// executable by Dcad.App.csproj). The app loads it as the last source of <see cref="LibraryService"/>
/// (LB-01); <see cref="Load"/> reads it alone, for tests and tools. Built-in parts
/// (<see cref="BuiltInParts"/>) live in code and are always resolvable, so they are not part of it.
/// </summary>
public static class BundledLibrary
{
    public static string DefaultRoot => Path.Combine(AppContext.BaseDirectory, "library");

    /// <summary>Loads the library at <paramref name="root"/>; a missing or broken library yields an empty catalog rather than failing startup.</summary>
    public static InMemoryPartCatalog Load(string? root = null)
    {
        var store = LibraryStore.Load([root ?? DefaultRoot]);
        return new InMemoryPartCatalog(store.Parts, store.Symbols);
    }
}
