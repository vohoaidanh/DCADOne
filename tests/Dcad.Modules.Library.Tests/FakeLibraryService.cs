// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Tests;

/// <summary>An in-memory library service: sources in a list (bundled last), the switches and moves the real one has, and
/// what was saved or deleted.</summary>
internal sealed class FakeLibraryService : ILibraryService
{
    private readonly List<LibrarySource> _sources = [];

    public FakeLibraryService(params LibrarySource[] sources) => _sources.AddRange(sources);

    public event EventHandler? Changed;

    public IPartCatalog Catalog { get; set; } = InMemoryPartCatalog.Empty;

    public IReadOnlyList<LibrarySource> Sources => _sources;

    public IReadOnlyList<LibraryProblem> Problems { get; set; } = [];

    public int Reloads { get; private set; }

    public Func<string, LibraryResult>? OnAdd { get; set; }

    /// <summary>Which source wins each id, and which hold it (shadowed copies too).</summary>
    public Dictionary<PartId, string[]> Holders { get; } = [];

    /// <summary>The attribute definitions the sources bring (CORE-B7).</summary>
    public IReadOnlyList<AttributeDef> AttributeDefs { get; set; } = [];

    public List<(string Source, Part Part)> SavedParts { get; } = [];

    public List<(string Source, SymbolRef Symbol)> SavedSymbols { get; } = [];

    public List<(string Source, PartId Part)> DeletedParts { get; } = [];

    public static LibrarySource User(string id, string name, bool readOnly = false, bool missing = false) =>
        new(id, name, "/libs/" + id, "1.0", LibrarySourceKind.User, Enabled: true, readOnly, missing, 3, 1, 0);

    public static LibrarySource Bundled() => new("dcad.base", "dcad base", "/app/library", "0.1.0", LibrarySourceKind.Bundled, true, true, false, 60, 45, 0);

    public string? SourceOf(PartId id) => Holders.TryGetValue(id, out var holders) ? holders[0] : null;

    public string? SourceOf(SymbolRef id) => Catalog.TryGetSymbol(id, out var symbol) ? symbol.SourceLibrary : null;

    public IReadOnlyList<string> SourcesHaving(PartId id) => Holders.TryGetValue(id, out var holders) ? holders : [];

    /// <summary>What a reload does instead of succeeding (a source that cannot be read).</summary>
    public Func<Task>? OnReload { get; set; }

    public Task ReloadAsync()
    {
        Reloads++;
        if (OnReload is { } reload)
        {
            return reload();
        }

        Raise();
        return Task.CompletedTask;
    }

    public LibraryResult AddSource(string folder) => OnAdd?.Invoke(folder) ?? Done(() => _sources.Insert(0, User("user." + Path.GetFileName(folder), Path.GetFileName(folder))));

    public LibraryResult CreateSource(string folder, string id, string name) =>
        _sources.Any(s => s.Id == id) ? new LibraryResult(false, "taken") : Done(() => _sources.Insert(0, User(id, name) with { Path = folder }));

    public LibraryResult RemoveSource(string sourceId) => Done(() => _sources.RemoveAll(s => s.Id == sourceId));

    public LibraryResult MoveSource(string sourceId, int newIndex) => Done(() =>
    {
        var source = _sources.Single(s => s.Id == sourceId);
        _sources.Remove(source);
        _sources.Insert(newIndex, source);
    });

    public LibraryResult SetEnabled(string sourceId, bool enabled) => Change(sourceId, s => s with { Enabled = enabled });

    public LibraryResult SetReadOnly(string sourceId, bool readOnly) => Change(sourceId, s => s with { ReadOnly = readOnly });

    public LibraryResult SavePart(string sourceId, Part part)
    {
        if (_sources.FirstOrDefault(s => s.Id == sourceId) is not { ReadOnly: false })
        {
            return new LibraryResult(false, "This library is read-only.");
        }

        SavedParts.Add((sourceId, part));
        return new LibraryResult(true, null);
    }

    public Dictionary<string, List<ProductGroup>> Groups { get; } = [];

    public Dictionary<string, List<FunctionDefinition>> Types { get; } = [];

    public IReadOnlyList<ProductGroup> ProductGroupsOf(string sourceId) => Groups.GetValueOrDefault(sourceId) ?? [];

    public LibraryResult SaveProductGroups(string sourceId, IReadOnlyList<ProductGroup> groups)
    {
        Groups[sourceId] = [.. groups];
        return LibraryResult.Ok;
    }

    public IReadOnlyList<FunctionDefinition> FunctionTypesOf(string sourceId) => Types.GetValueOrDefault(sourceId) ?? [];

    public LibraryResult SaveFunctionTypes(string sourceId, IReadOnlyList<FunctionDefinition> types)
    {
        Types[sourceId] = [.. types];
        return LibraryResult.Ok;
    }

    public Dictionary<string, SymbolGroupLayer> SymbolGroupFiles { get; } = [];

    /// <summary>Why <see cref="EditSymbolGroups"/> cannot write; null when it can.</summary>
    public string? SymbolGroupsError { get; set; }

    public SymbolGroupLayer SymbolGroupsOf(string sourceId) => SymbolGroupFiles.GetValueOrDefault(sourceId) ?? new SymbolGroupLayer { SourceLibrary = sourceId };

    /// <summary>Writes the layer and reloads, as the real service does: the catalog carries every source's layer, the highest first.</summary>
    public LibraryResult EditSymbolGroups(string sourceId, Func<SymbolGroupLayer, SymbolGroupLayer> change)
    {
        if (SymbolGroupsError is { } error)
        {
            return new LibraryResult(false, error);
        }

        SymbolGroupFiles[sourceId] = change(SymbolGroupsOf(sourceId));
        UseSymbolGroups();
        Raise();
        return LibraryResult.Ok;
    }

    public void UseSymbolGroups() => Catalog = new InMemoryPartCatalog(
        Catalog.Parts, Catalog.Symbols, functionTypes: Catalog.FunctionTypes, symbolGroups: [.. _sources.Select(s => SymbolGroupsOf(s.Id) with { SourceLibrary = s.Id })]);

    public LibraryResult DeletePart(string sourceId, PartId id)
    {
        DeletedParts.Add((sourceId, id));
        return new LibraryResult(true, null);
    }

    public LibraryResult SaveSymbol(string sourceId, LibrarySymbol symbol)
    {
        SavedSymbols.Add((sourceId, symbol.Id));
        return new LibraryResult(true, null);
    }

    public LibraryResult DeleteSymbol(string sourceId, SymbolRef id) => new(false, "not here");

    /// <summary>The parts each export wrote (by source id, or the manifest id of an items export).</summary>
    public List<(string Id, List<PartId> Parts)> Exports { get; } = [];

    public LibraryPackageInfo? PackageToRead { get; set; }

    public List<(string Folder, bool Replace)> Imports { get; } = [];

    public LibraryResult ExportPackage(string sourceId, Stream output, Func<Part, bool> include)
    {
        Exports.Add((sourceId, [.. Catalog.Parts.Where(p => p.SourceLibrary == sourceId && include(p)).Select(p => p.Id)]));
        return new LibraryResult(true, null);
    }

    public LibraryResult ExportPackage(Stream output, string id, string name, IEnumerable<Part> parts, IEnumerable<LibrarySymbol> symbols)
    {
        Exports.Add((id, [.. parts.Select(p => p.Id)]));
        return new LibraryResult(true, null);
    }

    public (LibraryPackageInfo? Info, string? Error) InspectPackage(Stream package) => PackageToRead is { } info ? (info, null) : (null, "bad package");

    public LibraryResult ImportPackage(Stream package, string folder, bool replace)
    {
        Imports.Add((folder, replace));
        return new LibraryResult(true, null);
    }

    /// <summary>The plot frames the sources hold (CR-34); each carries the source it is saved in.</summary>
    public List<PlotFrame> PlotFrameList { get; } = [];

    public IReadOnlyList<PlotFrame> PlotFrames => PlotFrameList;

    public IReadOnlyList<string> SourcesHavingPlotFrame(string id) => [.. PlotFrameList.Where(t => t.Id == id).Select(t => t.SourceLibrary!)];

    public LibraryResult SavePlotFrame(string sourceId, PlotFrame page)
    {
        if (_sources.FirstOrDefault(s => s.Id == sourceId) is not { ReadOnly: false })
        {
            return new LibraryResult(false, "This library is read-only.");
        }

        PlotFrameList.RemoveAll(t => t.Id == page.Id && t.SourceLibrary == sourceId);
        PlotFrameList.Add(page with { SourceLibrary = sourceId });
        Raise();
        return new LibraryResult(true, null);
    }

    public LibraryResult DeletePlotFrame(string sourceId, string plotFrameId)
    {
        var removed = PlotFrameList.RemoveAll(t => t.Id == plotFrameId && t.SourceLibrary == sourceId);
        Raise();
        return removed > 0 ? new LibraryResult(true, null) : new LibraryResult(false, "not in this library");
    }

    /// <summary>The title blocks the sources hold (CR-35 step 7); each carries the source it is saved in.</summary>
    public List<TitleBlock> TitleBlockList { get; } = [];

    public IReadOnlyList<TitleBlock> TitleBlocks => TitleBlockList;

    public IReadOnlyList<string> SourcesHavingTitleBlock(string id) => [.. TitleBlockList.Where(t => t.Id == id).Select(t => t.SourceLibrary!)];

    public LibraryResult SaveTitleBlock(string sourceId, TitleBlock block)
    {
        if (_sources.FirstOrDefault(s => s.Id == sourceId) is not { ReadOnly: false })
        {
            return new LibraryResult(false, "This library is read-only.");
        }

        TitleBlockList.RemoveAll(t => t.Id == block.Id && t.SourceLibrary == sourceId);
        TitleBlockList.Add(block with { SourceLibrary = sourceId });
        Raise();
        return new LibraryResult(true, null);
    }

    public LibraryResult DeleteTitleBlock(string sourceId, string titleBlockId)
    {
        var removed = TitleBlockList.RemoveAll(t => t.Id == titleBlockId && t.SourceLibrary == sourceId);
        Raise();
        return removed > 0 ? new LibraryResult(true, null) : new LibraryResult(false, "not in this library");
    }

    private readonly Dictionary<string, PlotFrame> _files = [];

    /// <summary>A file of a template is its id; the real format is the IO tests' business.</summary>
    public byte[] WritePlotFrameFile(PlotFrame page)
    {
        _files[page.Id] = page;
        return System.Text.Encoding.UTF8.GetBytes(page.Id);
    }

    public (PlotFrame? Frame, string? Error) ReadPlotFrameFile(byte[] file) =>
        _files.TryGetValue(System.Text.Encoding.UTF8.GetString(file), out var page) ? (page, null) : (null, "not a template file");

    public void Raise() => Changed?.Invoke(this, EventArgs.Empty);

    private LibraryResult Change(string id, Func<LibrarySource, LibrarySource> change) => Done(() =>
    {
        var i = _sources.FindIndex(s => s.Id == id);
        _sources[i] = change(_sources[i]);
    });

    private LibraryResult Done(Action change)
    {
        change();
        Raise();
        return new LibraryResult(true, null);
    }
}
