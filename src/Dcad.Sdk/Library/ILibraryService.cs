// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Sdk.Library;

/// <summary>Where a library source comes from (LB-01).</summary>
public enum LibrarySourceKind
{
    /// <summary>A folder the user listed in Settings ▸ Libraries (personal or company).</summary>
    User,

    /// <summary>The library shipped with dcad; always last and read-only.</summary>
    Bundled,
}

/// <summary>One library source as the app sees it (LB-01, LB-02). <see cref="Id"/> is the library id of its <c>library.json</c>.</summary>
public sealed record LibrarySource(
    string Id,
    string Name,
    string Path,
    string? Version,
    LibrarySourceKind Kind,
    bool Enabled,
    bool ReadOnly,
    bool Missing,
    int PartCount,
    int SymbolCount,
    int ProblemCount);

/// <summary>Something wrong found while loading a source (a file skipped, a shadowed copy, a duplicate id).</summary>
public sealed record LibraryProblem(string SourceId, string Code, string Message, string? File);

/// <summary>The outcome of a library change; <see cref="Error"/> is localized, ready to show.</summary>
public readonly record struct LibraryResult(bool Succeeded, string? Error)
{
    public static LibraryResult Ok { get; } = new(true, null);

    public static LibraryResult Fail(string error) => new(false, error);
}

/// <summary>
/// The app's libraries (LB-02, CORE-F5): one live catalog over every enabled source in priority order (project library ›
/// user sources › bundled › built-in parts), the sources themselves and the changes made to them. Reached through
/// <c>IUiHost.Library</c>.
/// </summary>
public interface ILibraryService
{
    /// <summary>One object for the app's life; its content is swapped on reload (its <see cref="IPartCatalog.Revision"/> changes).</summary>
    IPartCatalog Catalog { get; }

    /// <summary>Priority order, bundled last.</summary>
    IReadOnlyList<LibrarySource> Sources { get; }

    /// <summary>The attribute definitions of the loaded sources (CORE-B7, PE-09), merged by key, first source wins.</summary>
    IReadOnlyList<AttributeDef> AttributeDefs => [];

    IReadOnlyList<LibraryProblem> Problems { get; }

    /// <summary>On the UI thread, after a reload or any source change.</summary>
    event EventHandler? Changed;

    /// <summary>The id of the source whose copy the catalog uses; null when the part is not in the catalog.</summary>
    string? SourceOf(PartId id);

    string? SourceOf(SymbolRef id);

    /// <summary>Every source holding that part id, shadowed copies too, in priority order.</summary>
    IReadOnlyList<string> SourcesHaving(PartId id);

    Task ReloadAsync();

    /// <summary>Adds an existing library folder (one with <c>library.json</c>) first in the list.</summary>
    LibraryResult AddSource(string folder);

    /// <summary>Makes an empty library in an empty or absent folder and adds it first.</summary>
    LibraryResult CreateSource(string folder, string id, string name);

    /// <summary>Forgets a user source; never deletes its files.</summary>
    LibraryResult RemoveSource(string sourceId);

    /// <summary>Moves a user source to <paramref name="newIndex"/> among the user sources (the bundled one stays last).</summary>
    LibraryResult MoveSource(string sourceId, int newIndex);

    LibraryResult SetEnabled(string sourceId, bool enabled);

    LibraryResult SetReadOnly(string sourceId, bool isReadOnly);

    LibraryResult SavePart(string sourceId, Part part);

    LibraryResult DeletePart(string sourceId, PartId id);

    LibraryResult SaveSymbol(string sourceId, LibrarySymbol symbol);

    LibraryResult DeleteSymbol(string sourceId, SymbolRef id);

    /// <summary>
    /// Several saves or deletes in a row (a part and the symbols it maps): until the returned object is disposed they do
    /// not each reload the libraries; the dispose reloads once. Nothing to defer by default.
    /// </summary>
    IDisposable DeferReload() => NoDeferral.Instance;
}

/// <summary>The <see cref="ILibraryService.DeferReload"/> of a service that reloads nothing.</summary>
public sealed class NoDeferral : IDisposable
{
    public static NoDeferral Instance { get; } = new();

    public void Dispose()
    {
    }
}
