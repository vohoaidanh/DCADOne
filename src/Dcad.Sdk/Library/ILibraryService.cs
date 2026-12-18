// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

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
    int ProblemCount)
{
    /// <summary>CR-34: the plot frames this source holds.</summary>
    public int PlotFrameCount { get; init; }

    /// <summary>CR-35 step 7: the title blocks this source holds.</summary>
    public int TitleBlockCount { get; init; }
}

/// <summary>What a <c>.dcadlib</c> package holds (LB-33), read before anything is written.</summary>
public sealed record LibraryPackageInfo(string Id, string Name, string? Version, int Parts, int Symbols)
{
    /// <summary>CR-34: the plot frames in the package.</summary>
    public int PlotFrames { get; init; }

    /// <summary>CR-35 step 7: the title blocks in the package.</summary>
    public int TitleBlocks { get; init; }
}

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

    /// <summary>CR-34: the plot frames of the enabled sources, by id, the highest-priority copy of each (<see cref="PlotFrame.SourceLibrary"/> names its source).</summary>
    IReadOnlyList<PlotFrame> PlotFrames => [];

    /// <summary>CR-34: every source holding a copy of the template, shadowed ones too, in priority order.</summary>
    IReadOnlyList<string> SourcesHavingPlotFrame(string id) => [];

    /// <summary>CR-35 step 7: the title blocks of the enabled sources, by id, the highest-priority copy of each (<see cref="TitleBlock.SourceLibrary"/> names its source).</summary>
    IReadOnlyList<TitleBlock> TitleBlocks => [];

    /// <summary>CR-35 step 7: every source holding a copy of the title block, shadowed ones too, in priority order.</summary>
    IReadOnlyList<string> SourcesHavingTitleBlock(string id) => [];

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

    /// <summary>LB-32: a <c>.dcadlib</c> of a loaded source, leaving out the parts <paramref name="include"/> refuses.</summary>
    LibraryResult ExportPackage(string sourceId, Stream output, Func<Part, bool> include) => LibraryResult.Fail("Packages are not supported here.");

    /// <summary>LB-32: a <c>.dcadlib</c> of the given items under a manifest (the project library).</summary>
    LibraryResult ExportPackage(Stream output, string id, string name, IEnumerable<Part> parts, IEnumerable<LibrarySymbol> symbols) =>
        LibraryResult.Fail("Packages are not supported here.");

    /// <summary>LB-33: what a package holds, or why it is refused (the entry that failed); nothing is written.</summary>
    (LibraryPackageInfo? Info, string? Error) InspectPackage(Stream package) => (null, "Packages are not supported here.");

    /// <summary>
    /// LB-33: the package written into <paramref name="folder"/> and added as the first source; with
    /// <paramref name="replace"/> the loaded source of the same id is replaced (its folder kept as <c>&lt;folder&gt;.bak-&lt;date&gt;</c>).
    /// </summary>
    LibraryResult ImportPackage(Stream package, string folder, bool replace) => LibraryResult.Fail("Packages are not supported here.");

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

    /// <summary>P9: the product groups one source defines (its <c>product-groups.json</c>); none for a host without files.</summary>
    IReadOnlyList<ProductGroup> ProductGroupsOf(string sourceId) => [];

    /// <summary>P9: writes the product groups of a source of the user's own (the whole file).</summary>
    LibraryResult SaveProductGroups(string sourceId, IReadOnlyList<ProductGroup> groups) => LibraryResult.Fail("Product groups are not supported here.");

    /// <summary>P9: the function types one source defines (its <c>functions/*.json</c>); none for a host without files.</summary>
    IReadOnlyList<FunctionDefinition> FunctionTypesOf(string sourceId) => [];

    /// <summary>P9: writes the function types of a source of the user's own, one file per namespace (a namespace with no type
    /// left loses its file).</summary>
    LibraryResult SaveFunctionTypes(string sourceId, IReadOnlyList<FunctionDefinition> types) => LibraryResult.Fail("Function types are not supported here.");

    /// <summary>CR-40: how one source arranges the symbols (its <c>symbol-groups.json</c>); empty for a host without files.</summary>
    SymbolGroupLayer SymbolGroupsOf(string sourceId) => SymbolGroupLayer.Empty;

    /// <summary>CR-41: changes the arrangement of a source of the user's own. <paramref name="change"/> gets what the file says now,
    /// not what was loaded, so another person's entries in a shared library stay.</summary>
    LibraryResult EditSymbolGroups(string sourceId, Func<SymbolGroupLayer, SymbolGroupLayer> change) => LibraryResult.Fail("Symbol groups are not supported here.");

    LibraryResult DeleteSymbol(string sourceId, SymbolRef id);

    /// <summary>CR-34: a plot frame saved to a writable source (its id must be a library id, <c>namespace/name</c>).</summary>
    LibraryResult SavePlotFrame(string sourceId, PlotFrame page) => LibraryResult.Fail("Plot frames are not supported here.");

    LibraryResult DeletePlotFrame(string sourceId, string plotFrameId) => LibraryResult.Fail("Plot frames are not supported here.");

    /// <summary>CR-34: the file form of a plot frame (what a library holds, what Export writes).</summary>
    byte[] WritePlotFrameFile(PlotFrame page) => [];

    /// <summary>CR-34: a template read from its file form; the error is localized, ready to show.</summary>
    (PlotFrame? Frame, string? Error) ReadPlotFrameFile(byte[] file) => (null, "Plot frames are not supported here.");

    /// <summary>CR-35 step 7: a title block saved to a writable source (its id must be a library id, <c>namespace/name</c>).</summary>
    LibraryResult SaveTitleBlock(string sourceId, TitleBlock block) => LibraryResult.Fail("Title blocks are not supported here.");

    LibraryResult DeleteTitleBlock(string sourceId, string titleBlockId) => LibraryResult.Fail("Title blocks are not supported here.");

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
