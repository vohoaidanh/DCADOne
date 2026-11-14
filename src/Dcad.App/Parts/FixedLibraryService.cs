// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Sdk.Library;

namespace Dcad.App.Parts;

/// <summary>
/// A library service over one catalog that never changes and has no sources: what a shell made with a given catalog
/// (tests, an embedding host) offers. Every change is refused as read-only.
/// </summary>
public sealed class FixedLibraryService(IPartCatalog catalog) : ILibraryService
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public IPartCatalog Catalog { get; } = catalog ?? throw new ArgumentNullException(nameof(catalog));

    public IReadOnlyList<LibrarySource> Sources => [];

    public IReadOnlyList<LibraryProblem> Problems => [];

    public string? SourceOf(PartId id) => Catalog.TryGetPart(id, out var part) ? part.SourceLibrary : null;

    public string? SourceOf(SymbolRef id) => Catalog.TryGetSymbol(id, out var symbol) ? symbol.SourceLibrary : null;

    public IReadOnlyList<string> SourcesHaving(PartId id) => SourceOf(id) is { } source ? [source] : [];

    public Task ReloadAsync() => Task.CompletedTask;

    public LibraryResult AddSource(string folder) => ReadOnly();

    public LibraryResult CreateSource(string folder, string id, string name) => ReadOnly();

    public LibraryResult RemoveSource(string sourceId) => ReadOnly();

    public LibraryResult MoveSource(string sourceId, int newIndex) => ReadOnly();

    public LibraryResult SetEnabled(string sourceId, bool enabled) => ReadOnly();

    public LibraryResult SetReadOnly(string sourceId, bool isReadOnly) => ReadOnly();

    public LibraryResult SavePart(string sourceId, Part part) => ReadOnly();

    public LibraryResult DeletePart(string sourceId, PartId id) => ReadOnly();

    public LibraryResult SaveSymbol(string sourceId, LibrarySymbol symbol) => ReadOnly();

    public LibraryResult DeleteSymbol(string sourceId, SymbolRef id) => ReadOnly();

    private static LibraryResult ReadOnly() => LibraryResult.Fail(Strings.LibraryReadOnly);
}
