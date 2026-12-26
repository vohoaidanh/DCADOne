// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Concurrent;
using System.Globalization;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Sdk.Library;

namespace Dcad.App.Parts;

/// <summary>
/// The app's libraries (LB-01, LB-02, CORE-F5): the user sources of <see cref="AppSettings.LibrarySources"/> in priority
/// order, then the bundled library, loaded into one <see cref="LivePartCatalog"/> that every project's commands read.
/// <see cref="ReloadAsync"/> reads the files on a background thread and swaps the catalog's content on the UI thread
/// (the thread the service was made on); a change to a source (add, save, delete...) loads at once on the calling
/// thread. Every enabled source folder is watched; an outside change reloads after <see cref="QuietTime"/> of quiet.
/// </summary>
public sealed class LibraryService : ILibraryService, IDisposable
{
    public const string DefaultUserId = "user.local";

    public static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(500);

    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly AppSettingsStore _settings;
    private readonly string _bundledRoot;
    private readonly TimeProvider _time;
    private readonly Action<string> _deleteFile;
    private readonly SynchronizationContext? _ui;
    private readonly LivePartCatalog _catalog = new(InMemoryPartCatalog.Empty);
    private readonly Lock _gate = new();
    private readonly ConcurrentDictionary<string, LibraryProblem> _watchProblems = new(StringComparer.Ordinal);
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly List<LibrarySourceSetting> _entries;
    private Loaded _loaded = Loaded.Nothing;
    private Task? _running;
    private bool _pending;
    private ITimer? _quiet;
    private bool _disposed;
    private int _deferred;
    private bool _reloadDeferred;

    /// <summary>Files this service just wrote or deleted, until when: the watcher's echo of them is not another reload.</summary>
    private readonly ConcurrentDictionary<string, DateTimeOffset> _ownChanges = new(PathComparer);

    /// <summary>Counts what this service changed and loaded itself: files read before that are not put over it.</summary>
    private int _ownLoads;

    /// <param name="settings">Where the source list is read and kept.</param>
    /// <param name="bundledRoot">The shipped library; <see cref="BundledLibrary.DefaultRoot"/> by default.</param>
    /// <param name="defaultUserRoot">Where <i>My library</i> is made at the first start; <see cref="DefaultUserRoot"/> by default.</param>
    /// <param name="time">The clock of the quiet-time timer.</param>
    /// <param name="deleteFile">How a part or symbol file is deleted; to the OS recycle bin where there is one, by default.</param>
    public LibraryService(
        AppSettingsStore settings,
        string? bundledRoot = null,
        string? defaultUserRoot = null,
        TimeProvider? time = null,
        Action<string>? deleteFile = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _bundledRoot = Path.GetFullPath(bundledRoot ?? BundledLibrary.DefaultRoot);
        _time = time ?? TimeProvider.System;
        _deleteFile = deleteFile ?? DeleteToRecycleBin;
        _ui = SynchronizationContext.Current;
        _entries = [.. settings.Load().LibrarySources ?? FirstStart(defaultUserRoot ?? DefaultUserRoot)];
        Apply(SafeBuild([.. _entries]), raise: false);
    }

    public event EventHandler? Changed;

    /// <summary>The default personal library (LB-01): <c>Documents/dcad/Library</c>, id <see cref="DefaultUserId"/>.</summary>
    public static string DefaultUserRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "dcad", "Library");

    public IPartCatalog Catalog => _catalog;

    public IReadOnlyList<LibrarySource> Sources => _loaded.Sources;

    public IReadOnlyList<AttributeDef> AttributeDefs => _loaded.Store?.AttributeDefs ?? [];

    public IReadOnlyList<LibraryProblem> Problems => _loaded.Problems;

    public IReadOnlyList<PlotFrame> PlotFrames => [.. _loaded.Store?.PlotFrames ?? []];

    public IReadOnlyList<string> SourcesHavingPlotFrame(string id) => _loaded.Store?.PlotFrameHolders.GetValueOrDefault(id) ?? [];

    public IReadOnlyList<TitleBlock> TitleBlocks => [.. _loaded.Store?.TitleBlocks ?? []];

    public IReadOnlyList<string> SourcesHavingTitleBlock(string id) => _loaded.Store?.TitleBlockHolders.GetValueOrDefault(id) ?? [];

    public string? SourceOf(PartId id) => _catalog.TryGetPart(id, out var part) ? part.SourceLibrary : null;

    public string? SourceOf(SymbolRef id) => _catalog.TryGetSymbol(id, out var symbol) ? symbol.SourceLibrary : null;

    public IReadOnlyList<string> SourcesHaving(PartId id) => _loaded.Store?.PartHolders.GetValueOrDefault(id) ?? [];

    /// <summary>Calls made while a reload runs are merged into one more run; the task ends when that one is applied.</summary>
    public Task ReloadAsync()
    {
        lock (_gate)
        {
            if (_running is not null)
            {
                _pending = true;
                return _running;
            }

            _running = RunReloads();
            return _running;
        }
    }

    public LibraryResult AddSource(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var root = Path.GetFullPath(folder);
        if (SnapshotEntries().Exists(e => PathComparer.Equals(Path.GetFullPath(e.Path), root)) || PathComparer.Equals(root, _bundledRoot))
        {
            return LibraryResult.Fail(Strings.LibraryAlreadyListed);
        }

        if (!LibraryFolder.IsLibrary(root))
        {
            return LibraryResult.Fail(Strings.LibraryNoManifest);
        }

        // A source added later outranks the ones already there (a company library over the personal one, 14 §3).
        return ChangeEntries(entries => entries.Insert(0, new LibrarySourceSetting(root)));
    }

    public LibraryResult ExportPackage(string sourceId, Stream output, Func<Part, bool> include)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(include);
        if (Sources.FirstOrDefault(s => s.Id == sourceId) is not { Missing: false } source)
        {
            return LibraryResult.Fail(Fill(Strings.LibraryIdInvalid, sourceId));
        }

        var defs = Path.Combine(source.Path, ProjectLayout.AttributeDefsFile);
        return Packaged(() => LibraryPackage.Export(output, source.Id, source.Name, source.Version,
            _catalog.Parts.Where(p => p.SourceLibrary == sourceId && include(p)),
            _catalog.Symbols.Where(s => s.SourceLibrary == sourceId),
            File.Exists(defs) ? File.ReadAllBytes(defs) : null,
            PlotFrames.Where(t => t.SourceLibrary == sourceId),
            TitleBlocks.Where(t => t.SourceLibrary == sourceId).Select(t => t with { SourceLibrary = null }),
            LibraryPackage.VocabularyOf(source.Path)));
    }

    public LibraryResult ExportPackage(Stream output, string id, string name, IEnumerable<Part> parts, IEnumerable<LibrarySymbol> symbols) =>
        Packaged(() => LibraryPackage.Export(output, id, name, "0.1.0", parts, symbols));

    public (LibraryPackageInfo? Info, string? Error) InspectPackage(Stream package)
    {
        ArgumentNullException.ThrowIfNull(package);
        try
        {
            var info = LibraryPackage.Inspect(package);
            return (new LibraryPackageInfo(info.Id, info.Name, info.Version, info.Parts, info.Symbols) { PlotFrames = info.PlotFrames, TitleBlocks = info.TitleBlocks }, null);
        }
        catch (InvalidDataException ex)
        {
            return (null, ex.Message);
        }
    }

    public LibraryResult ImportPackage(Stream package, string folder, bool replace)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        try
        {
            var start = package.Position;
            var info = LibraryPackage.Inspect(package);
            package.Position = start;
            if (Sources.FirstOrDefault(s => s.Id == info.Id) is { } existing)
            {
                if (!replace)
                {
                    return LibraryResult.Fail(Fill(Strings.LibraryIdTaken, info.Id));
                }

                // The old folder stays beside the new one, renamed, so a replace can be undone by hand.
                var root = Path.GetFullPath(existing.Path);
                var backup = $"{root}.bak-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
                Directory.Move(root, backup);
                LibraryPackage.Extract(package, root);
                BackgroundTask.Run(ReloadAsync());
                return new LibraryResult(true, null);
            }

            var target = Path.GetFullPath(folder);
            LibraryPackage.Extract(package, target);
            return AddSource(target);
        }
        catch (InvalidDataException ex)
        {
            return LibraryResult.Fail(ex.Message);
        }
        catch (IOException ex)
        {
            return LibraryResult.Fail(ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            return LibraryResult.Fail(ex.Message);
        }
    }

    private static LibraryResult Packaged(Action write)
    {
        try
        {
            write();
            return new LibraryResult(true, null);
        }
        catch (IOException ex)
        {
            return LibraryResult.Fail(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return LibraryResult.Fail(ex.Message);
        }
    }

    public LibraryResult CreateSource(string folder, string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(name);
        var root = Path.GetFullPath(folder);
        if (!LibraryFolder.IsValidId(id))
        {
            return LibraryResult.Fail(Fill(Strings.LibraryIdInvalid, id));
        }

        if (Sources.Any(s => s.Id == id))
        {
            return LibraryResult.Fail(Fill(Strings.LibraryIdTaken, id));
        }

        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
        {
            return LibraryResult.Fail(Strings.LibraryFolderNotEmpty);
        }

        try
        {
            LibraryFolder.Create(root, id, name, Environment.UserName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return LibraryResult.Fail(Fill(Strings.LibraryWriteFailed, ex.Message));
        }

        return ChangeEntries(entries => entries.Insert(0, new LibrarySourceSetting(root)));
    }

    public LibraryResult RemoveSource(string sourceId) =>
        WithUserSource(sourceId, index => ChangeEntries(entries => entries.RemoveAt(index)));

    public LibraryResult MoveSource(string sourceId, int newIndex) =>
        WithUserSource(sourceId, index => ChangeEntries(entries =>
        {
            var entry = entries[index];
            entries.RemoveAt(index);
            entries.Insert(Math.Clamp(newIndex, 0, entries.Count), entry);
        }));

    public LibraryResult SetEnabled(string sourceId, bool enabled) =>
        WithUserSource(sourceId, index => ChangeEntries(entries => entries[index] = entries[index] with { Enabled = enabled }));

    public LibraryResult SetReadOnly(string sourceId, bool isReadOnly) =>
        WithUserSource(sourceId, index => ChangeEntries(entries => entries[index] = entries[index] with { ReadOnly = isReadOnly }));

    public LibraryResult SavePart(string sourceId, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return WithWritableSource(sourceId, source =>
        {
            if (PartValidator.Validate(part).Errors is [var error, ..])
            {
                return LibraryResult.Fail(error.Message);
            }

            var holders = _loaded.Store?.SymbolHolders;
            // A symbol saved to this source a moment ago is on disk before the catalog reloads (the editor saves the part's
            // own symbols first, then the part).
            // A function naming no symbol is drawn by its block's first symbol (ADR 0023 §2): only a named one must exist.
            if (PartFunctions.Of(part, _catalog).Select(m => m.Symbol).OfType<SymbolRef>()
                    .FirstOrDefault(s => !_catalog.TryGetSymbol(s, out _) && holders?.GetValueOrDefault(s)?.Contains(source.Id) != true
                    && !File.Exists(FileOf(source, ProjectLayout.SymbolPath(s)))) is { Value.Length: > 0 } unknown)
            {
                return LibraryResult.Fail(Fill(Strings.LibrarySymbolMissing, unknown.ToString()));
            }

            var relative = ProjectLayout.PartPath(part.Id);
            var path = FileOf(source, relative);
            var content = part with { SourceLibrary = null };
            if (File.Exists(path))
            {
                var stored = TryRead(() => PartFile.Read(File.ReadAllBytes(path), relative));
                if (stored is not null && stored with { Revision = 0 } == content with { Revision = 0 })
                {
                    return LibraryResult.Ok;
                }

                content = content with { Revision = stored is null ? 1 : stored.Revision + 1 };
            }
            else
            {
                content = content with { Revision = 1 };
            }

            return Write(path, PartFile.Write(content));
        });
    }

    public IReadOnlyList<ProductGroup> ProductGroupsOf(string sourceId)
    {
        if (Sources.FirstOrDefault(s => s.Id == sourceId) is not { Missing: false } source)
        {
            return [];
        }

        var path = FileOf(source, ProjectLayout.ProductGroupsFile);
        return File.Exists(path) ? TryRead(() => ProductGroupsFile.Read(File.ReadAllBytes(path), ProjectLayout.ProductGroupsFile)) ?? [] : [];
    }

    public LibraryResult SaveProductGroups(string sourceId, IReadOnlyList<ProductGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return WithWritableSource(sourceId, source =>
        {
            if (groups.GroupBy(g => g.Id).FirstOrDefault(g => g.Count() > 1) is { } twice)
            {
                return LibraryResult.Fail(Fill(Strings.LibraryVocabularyTwice, twice.Key.Value));
            }

            // What the page could not read it showed as empty: saving would lose the file.
            var path = FileOf(source, ProjectLayout.ProductGroupsFile);
            if (File.Exists(path) && TryRead(() => ProductGroupsFile.Read(File.ReadAllBytes(path), ProjectLayout.ProductGroupsFile)) is null)
            {
                return LibraryResult.Fail(Fill(Strings.LibraryFileUnreadable, ProjectLayout.ProductGroupsFile));
            }

            return Write(FileOf(source, ProjectLayout.ProductGroupsFile), ProductGroupsFile.Write(groups.OrderBy(g => g.Id)));
        });
    }

    public SymbolGroupLayer SymbolGroupsOf(string sourceId) =>
        (_loaded.Store?.SymbolGroupLayers.FirstOrDefault(l => l.SourceLibrary == sourceId) ?? SymbolGroupLayer.Empty) with { SourceLibrary = null };

    public LibraryResult EditSymbolGroups(string sourceId, Func<SymbolGroupLayer, SymbolGroupLayer> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return WithWritableSource(sourceId, source =>
        {
            var path = FileOf(source, ProjectLayout.SymbolGroupsFile);
            var now = File.Exists(path) ? TryRead(() => SymbolGroupsFile.Read(File.ReadAllBytes(path), ProjectLayout.SymbolGroupsFile)) : SymbolGroupLayer.Empty;

            // What could not be read was shown as empty: saving would lose the file.
            return now is null ? LibraryResult.Fail(Fill(Strings.LibraryFileUnreadable, ProjectLayout.SymbolGroupsFile)) : Write(path, SymbolGroupsFile.Write(change(now)));
        });
    }

    public IReadOnlyList<FunctionDefinition> FunctionTypesOf(string sourceId)
    {
        if (Sources.FirstOrDefault(s => s.Id == sourceId) is not { Missing: false } source)
        {
            return [];
        }

        var folder = FileOf(source, ProjectLayout.FunctionsFolder);
        if (!Directory.Exists(folder))
        {
            return [];
        }

        return
        [
            .. Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal)
                .SelectMany(file => TryRead(() => FunctionTypesFile.Read(File.ReadAllBytes(file), ProjectLayout.FunctionsFolder + "/" + Path.GetFileName(file))) ?? []),
        ];
    }

    public LibraryResult SaveFunctionTypes(string sourceId, IReadOnlyList<FunctionDefinition> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return WithWritableSource(sourceId, source =>
        {
            if (types.GroupBy(t => t.Id).FirstOrDefault(g => g.Count() > 1) is { } twice)
            {
                return LibraryResult.Fail(Fill(Strings.LibraryVocabularyTwice, twice.Key.ToString()));
            }

            if (types.SelectMany(FunctionTypes.Validate).FirstOrDefault() is { } invalid)
            {
                return LibraryResult.Fail(invalid.Message);
            }

            var folder = FileOf(source, ProjectLayout.FunctionsFolder);
            foreach (var existing in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json") : [])
            {
                var name = ProjectLayout.FunctionsFolder + "/" + Path.GetFileName(existing);
                if (TryRead(() => FunctionTypesFile.Read(File.ReadAllBytes(existing), name)) is null)
                {
                    return LibraryResult.Fail(Fill(Strings.LibraryFileUnreadable, name));
                }
            }

            var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in types.GroupBy(t => t.Id.Namespace).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var path = Path.Combine(folder, group.Key + ".json");
                kept.Add(path);
                var written = Write(path, FunctionTypesFile.Write(group.OrderBy(t => t.Id.ToString(), StringComparer.Ordinal)));
                if (!written.Succeeded)
                {
                    return written;
                }
            }

            foreach (var stale in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json").Where(f => !kept.Contains(f)).ToList() : [])
            {
                var deleted = Delete(stale, Path.GetFileName(stale));
                if (!deleted.Succeeded)
                {
                    return deleted;
                }
            }

            return LibraryResult.Ok;
        });
    }

    public LibraryResult SaveSymbol(string sourceId, LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return WithWritableSource(sourceId, source =>
        {
            if (SymbolValidator.Validate(symbol) is [var error, ..])
            {
                return LibraryResult.Fail(error.Message);
            }

            var relative = ProjectLayout.SymbolPath(symbol.Id);
            var path = FileOf(source, relative);
            var content = symbol with { SourceLibrary = null };
            if (File.Exists(path))
            {
                var stored = TryRead(() => SymbolFile.Read(File.ReadAllBytes(path), relative));
                if (stored is not null && stored with { Revision = 0 } == content with { Revision = 0 })
                {
                    return LibraryResult.Ok;
                }

                content = content with { Revision = stored is null ? 1 : stored.Revision + 1 };
            }
            else
            {
                content = content with { Revision = 1 };
            }

            return Write(path, SymbolFile.Write(content));
        });
    }

    public LibraryResult SavePlotFrame(string sourceId, PlotFrame page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return WithWritableSource(sourceId, source =>
        {
            if (FrameValidator.Validate(page, forLibrary: true) is [var error, ..])
            {
                return LibraryResult.Fail(error.Message);
            }

            var path = FileOf(source, ProjectLayout.PlotFramePath(page.Id));
            var bytes = PlotFrameFile.Write(page);
            if (File.Exists(path) && TryRead(() => File.ReadAllBytes(path)) is { } stored && stored.AsSpan().SequenceEqual(bytes))
            {
                return LibraryResult.Ok;
            }

            return Write(path, bytes);
        });
    }

    public byte[] WritePlotFrameFile(PlotFrame page) => PlotFrameFile.Write(page);

    public (PlotFrame? Frame, string? Error) ReadPlotFrameFile(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            var template = PlotFrameFile.Read(file, "template.json");
            return FrameValidator.Validate(template, forLibrary: true) is [var error, ..] ? (null, error.Message) : (template, null);
        }
        catch (ProjectFormatException ex)
        {
            return (null, ex.Message);
        }
    }

    public LibraryResult SaveTitleBlock(string sourceId, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return WithWritableSource(sourceId, source =>
        {
            if (FrameValidator.Validate(block, forLibrary: true) is [var error, ..])
            {
                return LibraryResult.Fail(error.Message);
            }

            var path = FileOf(source, ProjectLayout.TitleBlockPath(block.Id));
            var bytes = TitleBlockFile.Write(block);
            if (File.Exists(path) && TryRead(() => File.ReadAllBytes(path)) is { } stored && stored.AsSpan().SequenceEqual(bytes))
            {
                return LibraryResult.Ok;
            }

            return Write(path, bytes);
        });
    }

    public LibraryResult DeleteTitleBlock(string sourceId, string titleBlockId)
    {
        ArgumentNullException.ThrowIfNull(titleBlockId);
        return WithWritableSource(sourceId, source => Delete(FileOf(source, ProjectLayout.TitleBlockPath(titleBlockId)), titleBlockId));
    }

    public LibraryResult DeletePlotFrame(string sourceId, string plotFrameId)
    {
        ArgumentNullException.ThrowIfNull(plotFrameId);
        return WithWritableSource(sourceId, source => Delete(FileOf(source, ProjectLayout.PlotFramePath(plotFrameId)), plotFrameId));
    }

    public LibraryResult DeletePart(string sourceId, PartId id) =>
        WithWritableSource(sourceId, source => Delete(FileOf(source, ProjectLayout.PartPath(id)), id.ToString()));

    public LibraryResult DeleteSymbol(string sourceId, SymbolRef id) =>
        WithWritableSource(sourceId, source =>
        {
            var users = PartsOfSourceMapping(source, id);
            if (users.Count > 0)
            {
                var list = string.Join(", ", users.Take(5)) + (users.Count > 5 ? ", …" : string.Empty);
                return LibraryResult.Fail(Fill(Strings.LibrarySymbolInUse, id.ToString(), users.Count.ToString(CultureInfo.CurrentCulture), list));
            }

            return Delete(FileOf(source, ProjectLayout.SymbolPath(id)), id.ToString());
        });

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _quiet?.Dispose();
            _quiet = null;
        }

        StopWatching();
    }

    private static bool IsUnder(string path, string root) =>
        PathComparer.Equals(path, root)
        || path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static string FileOf(LibrarySource source, string relative) =>
        Path.Combine(source.Path, relative.Replace('/', Path.DirectorySeparatorChar));

    private static T? TryRead<T>(Func<T> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is ProjectFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void DeleteToRecycleBin(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static string Fill(string template, params string[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            template = template.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", values[i], StringComparison.Ordinal);
        }

        return template;
    }

    /// <summary>The first start (LB-01): <i>My library</i> at <paramref name="root"/>, made empty when the folder has nothing yet.</summary>
    private List<LibrarySourceSetting> FirstStart(string root)
    {
        var full = Path.GetFullPath(root);
        try
        {
            if (!LibraryFolder.IsLibrary(full) && (!Directory.Exists(full) || !Directory.EnumerateFileSystemEntries(full).Any()))
            {
                LibraryFolder.Create(full, DefaultUserId, Strings.LibraryMyLibrary, Environment.UserName);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The source stays listed and shows as missing or broken; the user can point it elsewhere.
        }

        List<LibrarySourceSetting> entries = [new(full)];
        _settings.TryUpdate(s => s with { LibrarySources = entries });
        return entries;
    }

    private async Task RunReloads()
    {
        try
        {
            while (true)
            {
                var before = Volatile.Read(ref _ownLoads);
                var entries = SnapshotEntries();
                var loaded = await Task.Run(() => SafeBuild(entries)).ConfigureAwait(false);
                var stale = false;
                await OnUi(() =>
                {
                    stale = Volatile.Read(ref _ownLoads) != before;
                    if (!stale)
                    {
                        Apply(loaded, raise: true);
                    }
                }).ConfigureAwait(false);
                if (stale && !_disposed)
                {
                    continue; // something was saved meanwhile: read again, what was read does not have it
                }

                lock (_gate)
                {
                    if (!_pending || _disposed)
                    {
                        _running = null;
                        return;
                    }

                    _pending = false;
                }
            }
        }
        catch
        {
            // Never leave a faulted run behind: the next reload starts afresh instead of returning this one forever.
            lock (_gate)
            {
                _running = null;
                _pending = false;
            }

            throw;
        }
    }

    /// <summary>
    /// <see cref="Build"/>, but a file another program holds or a folder that cannot be read keeps what was loaded and
    /// says so as a problem (<c>LIB_READ_FAILED</c>) instead of failing the reload.
    /// </summary>
    private Loaded SafeBuild(List<LibrarySourceSetting> entries)
    {
        try
        {
            return Build(entries);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var kept = _loaded;
            return kept with
            {
                Problems = [.. kept.Problems.Where(p => p.Code != "LIB_READ_FAILED"), new LibraryProblem(string.Empty, "LIB_READ_FAILED", Fill(Strings.LibraryReadFailed, ex.Message), null)],
            };
        }
    }

    /// <summary>The watcher's echo of this file is ours for a while. Said before the file is touched - the echo may come at once - and again
    /// after, as long as that took.</summary>
    private void OwnChange(string path) => _ownChanges[Path.GetFullPath(path)] = _time.GetUtcNow() + TimeSpan.FromSeconds(2);

    /// <summary>Loads what this service changed, at once.</summary>
    private void LoadOwnChange(List<LibrarySourceSetting> entries)
    {
        Interlocked.Increment(ref _ownLoads);
        Apply(SafeBuild(entries), raise: true);
    }

    /// <summary>After a write or delete: reload now, or once when the deferral ends.</summary>
    private void ReloadAfterChange(string path)
    {
        OwnChange(path);
        lock (_gate)
        {
            if (_deferred > 0)
            {
                _reloadDeferred = true;
                return;
            }
        }

        LoadOwnChange(SnapshotEntries());
    }

    public IDisposable DeferReload()
    {
        lock (_gate)
        {
            _deferred++;
        }

        return new Deferral(this);
    }

    private void EndDeferral()
    {
        bool reload;
        lock (_gate)
        {
            _deferred--;
            reload = _deferred == 0 && _reloadDeferred;
            _reloadDeferred &= !reload;
        }

        if (reload)
        {
            LoadOwnChange(SnapshotEntries());
        }
    }

    private sealed class Deferral(LibraryService service) : IDisposable
    {
        private bool _done;

        public void Dispose()
        {
            if (!_done)
            {
                _done = true;
                service.EndDeferral();
            }
        }
    }

    private List<LibrarySourceSetting> SnapshotEntries()
    {
        lock (_gate)
        {
            return [.. _entries];
        }
    }

    private Task OnUi(Action action)
    {
        if (_ui is null || SynchronizationContext.Current == _ui)
        {
            action();
            return Task.CompletedTask;
        }

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ui.Post(
            _ =>
            {
                try
                {
                    action();
                    done.SetResult();
                }
                catch (Exception ex)
                {
                    done.SetException(ex);
                }
            },
            null);
        return done.Task;
    }

    /// <summary>Reads every source; changes no state of the service (it runs on a background thread).</summary>
    private Loaded Build(List<LibrarySourceSetting> entries)
    {
        var sources = new List<Found>();
        foreach (var entry in entries)
        {
            var root = Path.GetFullPath(entry.Path);
            var missing = !Directory.Exists(root);
            sources.Add(new Found(entry, root, missing ? null : LibraryStore.ReadInfo(root), missing));
        }

        var bundledMissing = !Directory.Exists(_bundledRoot);
        sources.Add(new Found(null, _bundledRoot, bundledMissing ? null : LibraryStore.ReadInfo(_bundledRoot), bundledMissing));
        var roots = sources.Where(s => !s.Missing && (s.Entry?.Enabled ?? true)).Select(s => s.Root).ToList();
        var store = LibraryStore.Load(roots);
        var loadedIds = store.Libraries.ToDictionary(l => Path.GetFullPath(l.Root), l => l.Id, PathComparer);

        // A source's id is its library id. One whose id another loaded source holds is not loaded (LIB_DUPLICATE_ID) and
        // gets an id of its own, so it can still be removed, moved or switched off.
        string IdOf(Found s) =>
            loadedIds.TryGetValue(s.Root, out var id) ? id
            : s.Info is { } info && !loadedIds.ContainsValue(info.Id) ? info.Id
            : $"{s.Info?.Id ?? "folder"}@{s.Root}";
        var ids = sources.Select(IdOf).ToList();

        var problems = new List<LibraryProblem>();
        foreach (var issue in store.Issues)
        {
            var at = issue.File is { } file ? sources.FindIndex(s => IsUnder(Path.GetFullPath(file), s.Root)) : -1;
            problems.Add(new LibraryProblem(at >= 0 ? ids[at] : string.Empty, issue.Code == "LIBRARY_DUPLICATE" ? "LIB_DUPLICATE_ID" : issue.Code, issue.Message, issue.File));
        }

        problems.AddRange(_watchProblems.Values);
        var list = new List<LibrarySource>();
        for (var i = 0; i < sources.Count; i++)
        {
            var (entry, root, info, missing) = sources[i];
            var id = ids[i];
            var bundled = entry is null;
            var readOnly = bundled || entry!.ReadOnly || (!missing && !LibraryFolder.CanWrite(root));
            list.Add(new LibrarySource(
                id,
                missing ? Strings.LibraryFolderMissing : info?.Name ?? Path.GetFileName(root),
                root,
                info?.Version,
                bundled ? LibrarySourceKind.Bundled : LibrarySourceKind.User,
                entry?.Enabled ?? true,
                readOnly,
                missing,
                store.PartHolders.Count(h => h.Value.Contains(id)),
                store.SymbolHolders.Count(h => h.Value.Contains(id)),
                problems.Count(p => p.SourceId == id))
            {
                PlotFrameCount = store.PlotFrameHolders.Count(h => h.Value.Contains(id)),
                TitleBlockCount = store.TitleBlockHolders.Count(h => h.Value.Contains(id)),
            });
        }

        return new Loaded(store, list, problems, roots);
    }

    private void Apply(Loaded loaded, bool raise)
    {
        if (_disposed)
        {
            return;
        }

        var watched = _loaded.Roots;
        _loaded = loaded;
        _catalog.Swap(loaded.Store ?? (IPartCatalog)InMemoryPartCatalog.Empty);
        if (!watched.SequenceEqual(loaded.Roots, PathComparer))
        {
            Watch(loaded.Roots);
        }

        if (raise)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A change of the source list: kept in the settings, then loaded at once.</summary>
    private LibraryResult ChangeEntries(Action<List<LibrarySourceSetting>> change)
    {
        List<LibrarySourceSetting> entries;
        lock (_gate)
        {
            change(_entries);
            entries = [.. _entries];
        }

        _settings.TryUpdate(s => s with { LibrarySources = entries });
        LoadOwnChange(entries);
        return LibraryResult.Ok;
    }

    /// <summary>Runs <paramref name="action"/> with the entry index of a user source (user sources come first in <see cref="Sources"/>, in entry order).</summary>
    private LibraryResult WithUserSource(string sourceId, Func<int, LibraryResult> action)
    {
        var at = Sources.ToList().FindIndex(s => s.Id == sourceId);
        if (at < 0)
        {
            return LibraryResult.Fail(Fill(Strings.LibrarySourceUnknown, sourceId));
        }

        return Sources[at].Kind == LibrarySourceKind.Bundled ? LibraryResult.Fail(Strings.LibraryBundledFixed) : action(at);
    }

    private LibraryResult WithWritableSource(string sourceId, Func<LibrarySource, LibraryResult> action)
    {
        if (Sources.FirstOrDefault(s => s.Id == sourceId) is not { } source)
        {
            return LibraryResult.Fail(Fill(Strings.LibrarySourceUnknown, sourceId));
        }

        if (source.Missing)
        {
            return LibraryResult.Fail(Strings.LibraryFolderMissing);
        }

        return source.ReadOnly ? LibraryResult.Fail(Strings.LibraryReadOnly) : action(source);
    }

    private LibraryResult Write(string path, byte[] bytes)
    {
        OwnChange(path);
        try
        {
            LibraryFolder.WriteAtomically(path, bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ownChanges.TryRemove(Path.GetFullPath(path), out _);
            return LibraryResult.Fail(Fill(Strings.LibraryWriteFailed, ex.Message));
        }

        ReloadAfterChange(path);
        return LibraryResult.Ok;
    }

    private LibraryResult Delete(string path, string what)
    {
        if (!File.Exists(path))
        {
            return LibraryResult.Fail(Fill(Strings.LibraryItemMissing, what));
        }

        OwnChange(path);
        try
        {
            _deleteFile(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            _ownChanges.TryRemove(Path.GetFullPath(path), out _);
            return LibraryResult.Fail(Fill(Strings.LibraryWriteFailed, ex.Message));
        }

        ReloadAfterChange(path);
        return LibraryResult.Ok;
    }

    /// <summary>The parts of this source's own files (not the copies another source wins with) that map <paramref name="symbol"/>.</summary>
    private List<string> PartsOfSourceMapping(LibrarySource source, SymbolRef symbol)
    {
        var users = new List<string>();
        foreach (var (id, holders) in _loaded.Store?.PartHolders ?? new Dictionary<PartId, IReadOnlyList<string>>())
        {
            var relative = ProjectLayout.PartPath(id);
            var path = FileOf(source, relative);
            if (holders.Contains(source.Id) && File.Exists(path)
                && TryRead(() => PartFile.Read(File.ReadAllBytes(path), relative)) is { } part && SymbolResolver.References(_catalog, part).Contains(symbol))
            {
                users.Add(id.ToString());
            }
        }

        users.Sort(StringComparer.Ordinal);
        return users;
    }

    private void Watch(IReadOnlyList<string> roots)
    {
        StopWatching();
        foreach (var root in roots)
        {
            try
            {
                var watcher = new FileSystemWatcher(root, "*.json")
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                };
                watcher.Changed += (_, e) => Poke(e.FullPath);
                watcher.Created += (_, e) => Poke(e.FullPath);
                watcher.Deleted += (_, e) => Poke(e.FullPath);
                watcher.Renamed += (_, e) => Poke(e.FullPath);
                watcher.Error += (_, e) => WatchFailed(root, e.GetException().Message);
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                WatchFailed(root, ex.Message);
            }
        }
    }

    private void StopWatching()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    /// <summary>A watcher error is reported once per source; the source still loads (LB-02).</summary>
    private void WatchFailed(string root, string message)
    {
        var id = _loaded.Sources.FirstOrDefault(s => PathComparer.Equals(s.Path, root))?.Id ?? root;
        if (_watchProblems.TryAdd(id, new LibraryProblem(id, "LIB_WATCH_FAILED", Fill(Strings.LibraryWatchFailed, message), root)))
        {
            Poke();
        }
    }

    /// <summary>An outside change: reload after <see cref="QuietTime"/> without another one. The echo of a file this service
    /// wrote itself a moment ago is not one (it was reloaded already).</summary>
    private void Poke(string? path = null)
    {
        if (path is not null && _ownChanges.TryGetValue(path, out var until))
        {
            if (_time.GetUtcNow() <= until)
            {
                return;
            }

            _ownChanges.TryRemove(path, out _);
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _quiet ??= _time.CreateTimer(_ => BackgroundTask.Run(ReloadAsync()), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _quiet.Change(QuietTime, Timeout.InfiniteTimeSpan);
        }
    }

    private sealed record Found(LibrarySourceSetting? Entry, string Root, LibraryInfo? Info, bool Missing);

    private sealed record Loaded(LibraryStore? Store, IReadOnlyList<LibrarySource> Sources, IReadOnlyList<LibraryProblem> Problems, IReadOnlyList<string> Roots)
    {
        public static Loaded Nothing { get; } = new(null, [], [], []);
    }
}
