// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Sdk.Library;

namespace Dcad.App.Tests;

/// <summary>LB-01, LB-02: library sources in priority order, one live catalog, saving and deleting, the folder watch.</summary>
public sealed class LibraryServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dcad-library-tests", Guid.NewGuid().ToString("N"));
    private readonly List<LibraryService> _services = [];

    public void Dispose()
    {
        foreach (var service in _services)
        {
            service.Dispose();
        }

        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A watcher may still hold the folder for a moment; the temp folder is cleaned by the OS.
        }
    }

    private static string RepoLibrary
    {
        get
        {
            var dir = AppContext.BaseDirectory;
            while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return Path.Combine(dir ?? throw new InvalidOperationException("Could not find repository root."), "library");
        }
    }

    /// <summary>A bundled part (drawn by a bundled symbol) under another id, with its own description.</summary>
    private static Part Battery(string id, string description) =>
        BundledLibrary.Load(Path.Combine(RepoLibrary, "..", "tests", "TestLibrary"), RepoLibrary).Parts.First(p => p.Id == PartId.Parse("generic/battery")) with
        {
            Id = PartId.Parse(id),
            Mpn = id.Split('/')[1],
            Description = description,
            SourceLibrary = null,
        };

    private AppSettingsStore Settings(IReadOnlyList<LibrarySourceSetting>? sources)
    {
        var store = new AppSettingsStore(Path.Combine(_folder, "settings", Guid.NewGuid().ToString("N") + ".json"));
        if (sources is not null)
        {
            store.Save(new AppSettings { LibrarySources = sources });
        }

        return store;
    }

    private string NewLibrary(string name, string id)
    {
        var root = Path.Combine(_folder, name);
        LibraryFolder.Create(root, id, name, "test");
        return root;
    }

    private LibraryService Service(AppSettingsStore settings, string? defaultUserRoot = null)
    {
        var service = new LibraryService(settings, RepoLibrary, defaultUserRoot ?? Path.Combine(_folder, "my"), deleteFile: File.Delete);
        _services.Add(service);
        return service;
    }

    private static void WritePart(string root, Part part)
    {
        var path = Path.Combine(root, ProjectLayout.PartPath(part.Id).Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, PartFile.Write(part));
    }

    [Fact]
    public void TheFirstStart_MakesMyLibrary_BeforeTheBundledOne()
    {
        var settings = Settings(null);

        var service = Service(settings);

        Assert.Equal(LibraryService.DefaultUserId, service.Sources[0].Id);
        Assert.Equal(LibrarySourceKind.User, service.Sources[0].Kind);
        Assert.False(service.Sources[0].ReadOnly);
        Assert.Equal((LibrarySourceKind.Bundled, true), (service.Sources[^1].Kind, service.Sources[^1].ReadOnly));
        Assert.True(service.Catalog.TryGetSymbol(SymbolRef.Parse("dcad.iec/battery"), out _)); // the bundled library is loaded (its parts are rebuilt, ADR 0023 P11)
        Assert.Single(settings.Load().LibrarySources!);
    }

    [Fact]
    public async Task ALibrarysOwnProductGroupsAndFunctionTypes_AreWrittenAndReadBack_AndTheCatalogHasThem()
    {
        var personal = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(personal)]));
        var group = new ProductGroup { Id = ProductGroupId.Parse("electrical/relays/latching"), Functions = [FunctionTypeId.Parse("user/latch")] };
        var latch = new FunctionDefinition { Id = FunctionTypeId.Parse("user/latch"), Points = ["S", "R", "C"], Main = true };

        Assert.True(service.SaveProductGroups("user.me", [group]).Succeeded);
        Assert.True(service.SaveFunctionTypes("user.me", [latch]).Succeeded);
        Assert.False(service.SaveFunctionTypes("user.me", [latch, latch]).Succeeded);
        await service.ReloadAsync();

        Assert.Equal([group], service.ProductGroupsOf("user.me"));
        Assert.Equal([latch], service.FunctionTypesOf("user.me"));
        Assert.True(File.Exists(Path.Combine(personal, "functions", "user.json")));
        Assert.NotNull(ProductGroups.Find(service.Catalog, group.Id));
        Assert.NotNull(FunctionTypes.Find(service.Catalog, latch.Id));
        Assert.False(service.SaveProductGroups(service.Sources[^1].Id, [group]).Succeeded); // dcad's own is read-only
    }

    [Fact]
    public async Task ALibrarysOwnSymbolGroups_LieOverDcads_AndGoingBackGivesDcadsAgain()
    {
        var personal = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(personal)]));
        Assert.True(service.Catalog.TryGetSymbol(SymbolRef.Parse("dcad.iec/fuse"), out var fuse));
        var before = SymbolGroups.Of(service.Catalog).PlaceOf(fuse);
        var box = SymbolGroupId.Parse("acme/power-box");
        var mine = new SymbolGroupLayer
        {
            Groups = [new SymbolGroup { Id = box, Order = 5 }],
            Functions = ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty.SetItem(FunctionTypeId.Parse("dcad/fuse"), box),
        };

        Assert.True(service.EditSymbolGroups("user.me", _ => mine).Succeeded);
        Assert.Equal(new SymbolPlace(box, "user.me", ByType: true), SymbolGroups.Of(service.Catalog).PlaceOf(fuse));
        Assert.Equal(mine, service.SymbolGroupsOf("user.me"));

        // A colleague's entry written meanwhile to the shared file is there for the next change.
        File.WriteAllText(Path.Combine(personal, "symbol-groups.json"), """{ "formatVersion": 1, "hidden": [ "dcad.iec/lamp" ] }""");
        Assert.True(service.EditSymbolGroups("user.me", l => mine with { Hidden = l.Hidden }).Succeeded);
        Assert.True(SymbolGroups.Of(service.Catalog).IsHidden(SymbolRef.Parse("dcad.iec/lamp")));
        Assert.False(service.EditSymbolGroups(service.Sources[^1].Id, _ => mine).Succeeded); // dcad's own is read-only

        File.Delete(Path.Combine(personal, "symbol-groups.json"));
        await service.ReloadAsync();
        Assert.Equal(before, SymbolGroups.Of(service.Catalog).PlaceOf(fuse));

        File.WriteAllText(Path.Combine(personal, "symbol-groups.json"), "{ not json");
        await service.ReloadAsync();
        Assert.False(service.EditSymbolGroups("user.me", _ => mine).Succeeded);
        Assert.Equal("{ not json", File.ReadAllText(Path.Combine(personal, "symbol-groups.json")));
        Assert.Equal(before, SymbolGroups.Of(service.Catalog).PlaceOf(fuse));
    }

    [Fact]
    public void AVocabularyFileThatCannotBeRead_IsNeverWrittenOverOrDeleted()
    {
        var personal = NewLibrary("personal", "user.me");
        Directory.CreateDirectory(Path.Combine(personal, "functions"));
        File.WriteAllText(Path.Combine(personal, "functions", "other.json"), "{ not json");
        File.WriteAllText(Path.Combine(personal, "product-groups.json"), "{ not json");
        var service = Service(Settings([new(personal)]));
        var latch = new FunctionDefinition { Id = FunctionTypeId.Parse("user/latch"), Points = ["S", "R"] };

        var types = service.SaveFunctionTypes("user.me", [latch]);
        var groups = service.SaveProductGroups("user.me", [new ProductGroup { Id = ProductGroupId.Parse("electrical/x") }]);

        Assert.False(types.Succeeded);
        Assert.False(groups.Succeeded);
        Assert.Equal("{ not json", File.ReadAllText(Path.Combine(personal, "functions", "other.json")));
        Assert.Equal("{ not json", File.ReadAllText(Path.Combine(personal, "product-groups.json")));
    }

    [Fact]
    public void TheFirstSource_WinsAndShadowsTheOthers()
    {
        var company = NewLibrary("company", "acme.parts");
        var personal = NewLibrary("personal", "user.me");
        WritePart(company, Battery("acme/bat-1", "company copy"));
        WritePart(personal, Battery("acme/bat-1", "personal copy"));

        var service = Service(Settings([new(company), new(personal)]));

        Assert.True(service.Catalog.TryGetPart(PartId.Parse("acme/bat-1"), out var part));
        Assert.Equal("company copy", part.Description);
        Assert.Equal("acme.parts", service.SourceOf(part.Id));
        Assert.Equal(["acme.parts", "user.me"], service.SourcesHaving(part.Id));
        Assert.Contains(service.Problems, p => p.Code == "PART_SHADOWED" && p.SourceId == "user.me");
    }

    [Fact]
    public void Add_Move_Remove_ChangeThePriority_AndNeverDeleteFiles()
    {
        var personal = NewLibrary("personal", "user.me");
        var company = NewLibrary("company", "acme.parts");
        WritePart(company, Battery("acme/bat-1", "company copy"));
        WritePart(personal, Battery("acme/bat-1", "personal copy"));
        var settings = Settings([new(personal)]);
        var service = Service(settings);
        var catalog = service.Catalog;
        var changes = 0;
        service.Changed += (_, _) => changes++;

        Assert.True(service.AddSource(company).Succeeded);
        Assert.Equal("acme.parts", service.Sources[0].Id); // added first
        Assert.Equal("acme.parts", service.SourceOf(PartId.Parse("acme/bat-1")));

        Assert.True(service.MoveSource("user.me", 0).Succeeded);
        Assert.Equal("user.me", service.SourceOf(PartId.Parse("acme/bat-1")));

        Assert.True(service.RemoveSource("acme.parts").Succeeded);
        Assert.DoesNotContain(service.Sources, s => s.Id == "acme.parts");
        Assert.True(File.Exists(Path.Combine(company, ProjectLayout.LibraryManifestFile)));
        Assert.Same(catalog, service.Catalog);
        Assert.Equal(3, changes);
        Assert.Equal([personal], settings.Load().LibrarySources!.Select(s => s.Path));
        Assert.False(service.AddSource(Path.Combine(_folder, "nothing-here")).Succeeded);
        Assert.False(service.RemoveSource(service.Sources[^1].Id).Succeeded); // the bundled library stays
    }

    [Fact]
    public void S6_ExportARemovedLibrary_ImportItBack_TheSamePartsAreThere()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        Assert.True(service.SavePart("user.me", Battery("acme/bat-1", "first")).Succeeded);
        Assert.True(service.SavePart("user.me", Battery("acme/bat-2", "second") with { Provenance = new Provenance("manual") { License = "Proprietary" } }).Succeeded);
        using var package = new MemoryStream();

        Assert.True(service.ExportPackage("user.me", package, p => p.Provenance?.License?.StartsWith("Proprietary", StringComparison.Ordinal) != true).Succeeded);
        Assert.True(service.RemoveSource("user.me").Succeeded);
        Assert.False(service.Catalog.TryGetPart(PartId.Parse("acme/bat-1"), out _));
        package.Position = 0;
        var (info, error) = service.InspectPackage(package);
        Assert.Null(error);
        Assert.Equal(("user.me", 1), (info!.Id, info.Parts));
        package.Position = 0;
        var imported = Path.Combine(_folder, "imported");
        Assert.True(service.ImportPackage(package, imported, replace: false).Succeeded);

        Assert.True(service.Catalog.TryGetPart(PartId.Parse("acme/bat-1"), out var back));
        Assert.Equal(("user.me", "first"), (back.SourceLibrary, back.Description));
        Assert.False(service.Catalog.TryGetPart(PartId.Parse("acme/bat-2"), out _)); // restricted, left out
        Assert.Equal("user.me", service.Sources[0].Id);
    }

    [Fact]
    public void S6_ImportingAPackageOfALoadedId_ReplacesIt_KeepingTheOldFolder()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        Assert.True(service.SavePart("user.me", Battery("acme/bat-1", "old")).Succeeded);
        using var package = new MemoryStream();
        Assert.True(service.ExportPackage(package, "user.me", "personal", [Battery("acme/bat-1", "new")], []).Succeeded);

        package.Position = 0;
        Assert.False(service.ImportPackage(package, Path.Combine(_folder, "x"), replace: false).Succeeded);
        package.Position = 0;
        Assert.True(service.ImportPackage(package, Path.Combine(_folder, "x"), replace: true).Succeeded);

        Assert.Single(Directory.GetDirectories(_folder, "personal.bak-*"));
        Assert.True(File.Exists(Path.Combine(root, ProjectLayout.PartPath(PartId.Parse("acme/bat-1")).Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public void SavePart_BumpsTheRevision_OnlyWhenTheContentChanges()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        var catalog = service.Catalog;
        var id = PartId.Parse("acme/bat-1");

        Assert.True(service.SavePart("user.me", Battery(id.ToString(), "first") with { Revision = 7 }).Succeeded);
        Assert.True(catalog.TryGetPart(id, out var first));
        Assert.True(service.SavePart("user.me", Battery(id.ToString(), "first")).Succeeded);
        Assert.True(catalog.TryGetPart(id, out var same));
        Assert.True(service.SavePart("user.me", Battery(id.ToString(), "second")).Succeeded);
        Assert.True(catalog.TryGetPart(id, out var second));

        Assert.Equal(1, first.Revision);
        Assert.Equal(1, same.Revision);
        Assert.Equal((2, "second"), (second.Revision, second.Description));
        Assert.Same(catalog, service.Catalog);
        Assert.Equal("user.me", service.SourceOf(id));
    }

    [Fact]
    public void SavesInADeferral_ReloadOnce_WhenItEnds()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        var changes = 0;
        service.Changed += (_, _) => changes++;

        using (service.DeferReload())
        {
            Assert.True(service.SavePart("user.me", Battery("acme/bat-1", "a")).Succeeded);
            Assert.True(service.SavePart("user.me", Battery("acme/bat-2", "b")).Succeeded);
            Assert.Equal(0, changes);
        }

        Assert.Equal(1, changes);
        Assert.True(service.Catalog.TryGetPart(PartId.Parse("acme/bat-1"), out _));
        Assert.True(service.Catalog.TryGetPart(PartId.Parse("acme/bat-2"), out _));
    }

    /// <summary>What is posted to it waits until <see cref="Run"/>, as work for a busy window does.</summary>
    private sealed class WaitingContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback Work, object? State)> _posted = [];

        public override void Post(SendOrPostCallback d, object? state) => _posted.Add((d, state));

        /// <summary>Waits for work to be there, and leaves it.</summary>
        public void WaitForWork()
        {
            var work = Take();
            _posted.Add(work);
        }

        public void RunUntil(Task done)
        {
            while (!done.IsCompleted)
            {
                if (_posted.TryTake(out var work, 20))
                {
                    work.Work(work.State);
                }
            }
        }

        private (SendOrPostCallback Work, object? State) Take() =>
            _posted.TryTake(out var work, TimeSpan.FromSeconds(60)) ? work : throw new TimeoutException("Nothing was posted.");
    }

    [Fact]
    public void AReloadBegunBeforeASave_DoesNotPutTheOldListBack()
    {
        var root = NewLibrary("personal", "user.me");
        var window = new WaitingContext();
        var before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(window);
        try
        {
            var service = Service(Settings([new(root)]));
            var reload = service.ReloadAsync();
            window.WaitForWork(); // the files are read, and what they were waits for the window
            Assert.True(service.SavePart("user.me", Battery("acme/bat-1", "a")).Succeeded);

            window.RunUntil(reload);

            Assert.True(service.Catalog.TryGetPart(PartId.Parse("acme/bat-1"), out _));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    [Fact]
    public async Task ItsOwnChange_IsNoOutsideChange_HoweverSoonTheFolderTellsOfIt()
    {
        var root = NewLibrary("personal", "user.me");
        var service = new LibraryService(Settings([new(root)]), RepoLibrary, Path.Combine(_folder, "my"), deleteFile: path =>
        {
            File.Delete(path);
            Thread.Sleep(300); // the folder tells of it before the service goes on
        });
        _services.Add(service);
        Assert.True(service.SavePart("user.me", Battery("acme/bat-1", "a")).Succeeded);
        var changes = 0;
        service.Changed += (_, _) => Interlocked.Increment(ref changes);

        Assert.True(service.DeletePart("user.me", PartId.Parse("acme/bat-1")).Succeeded);
        Assert.Equal(1, changes);
        var outside = new TaskCompletionSource();
        service.Changed += (_, _) => outside.TrySetResult();
        await Task.WhenAny(outside.Task, Task.Delay(LibraryService.QuietTime * 5, TestContext.Current.CancellationToken)); // nothing must come

        Assert.Equal(1, changes);
    }

    [Fact]
    public void AReadOnlySource_RefusesEveryWrite()
    {
        var root = NewLibrary("company", "acme.parts");
        var service = Service(Settings([new(root, ReadOnly: true)]));

        var result = service.SavePart("acme.parts", Battery("acme/bat-1", "x"));

        Assert.True(service.Sources[0].ReadOnly);
        Assert.Equal(LibraryResult.Fail(Strings.LibraryReadOnly), result);
        Assert.False(service.SavePart(service.Sources[^1].Id, Battery("acme/bat-1", "x")).Succeeded); // bundled
    }

    [Fact]
    public void AnInvalidPartOrAMissingSymbol_IsRefused()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        var part = Battery("acme/bat-1", "x");

        Assert.False(service.SavePart("user.me", part with { Mpn = string.Empty }).Succeeded);
        var unknown = part with { Functions = [part.Functions[0] with { Symbol = SymbolRef.Parse("user.me/nothing") }] };
        Assert.Equal(LibraryResult.Fail(Strings.LibrarySymbolMissing.Replace("{0}", "user.me/nothing", StringComparison.Ordinal)), service.SavePart("user.me", unknown));
    }

    [Fact]
    public void APartMappingASymbolJustSavedToItsLibrary_IsSavedBeforeTheCatalogReloads()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        Assert.True(service.Catalog.TryGetSymbol(SymbolRef.Parse("dcad.iec/battery"), out var bundled));
        var symbol = bundled with { Id = SymbolRef.Parse("user.sym/sv-12"), SourceLibrary = null };
        var part = Battery("acme/sv-12", "x");
        part = part with { Functions = [part.Functions[0] with { Symbol = symbol.Id }] };

        using (service.DeferReload()) // as the editor saves: its symbols, then the part, one reload after
        {
            Assert.True(service.SaveSymbol("user.me", symbol).Succeeded);
            Assert.False(service.Catalog.TryGetSymbol(symbol.Id, out _));
            Assert.True(service.SavePart("user.me", part).Succeeded);
        }

        Assert.True(service.Catalog.TryGetPart(part.Id, out _));
    }

    [Fact]
    public void ASymbolMappedByAPartOfItsLibrary_CannotBeDeleted()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        Assert.True(service.Catalog.TryGetSymbol(SymbolRef.Parse("dcad.iec/battery"), out var bundled));
        var symbol = bundled with { Id = SymbolRef.Parse("user.me/battery"), SourceLibrary = null };
        Assert.True(service.SaveSymbol("user.me", symbol).Succeeded);
        var part = Battery("acme/bat-1", "x");
        part = part with { Functions = [part.Functions[0] with { Symbol = symbol.Id }] };
        Assert.True(service.SavePart("user.me", part).Succeeded);

        var refused = service.DeleteSymbol("user.me", symbol.Id);

        Assert.False(refused.Succeeded);
        Assert.Contains("acme/bat-1", refused.Error, StringComparison.Ordinal);
        Assert.True(service.DeletePart("user.me", part.Id).Succeeded);
        Assert.True(service.DeleteSymbol("user.me", symbol.Id).Succeeded);
        Assert.False(service.Catalog.TryGetSymbol(symbol.Id, out _));
    }

    [Fact]
    public void TwoSourcesWithOneId_LoadOnlyTheFirst()
    {
        var first = NewLibrary("first", "user.same");
        var second = NewLibrary("second", "user.same");
        WritePart(second, Battery("acme/bat-2", "only in the second"));

        var service = Service(Settings([new(first), new(second)]));

        Assert.Contains(service.Problems, p => p.Code == "LIB_DUPLICATE_ID");
        Assert.False(service.Catalog.TryGetPart(PartId.Parse("acme/bat-2"), out _));
        Assert.Equal("user.same", service.Sources[0].Id);
        Assert.NotEqual("user.same", service.Sources[1].Id);
        Assert.True(service.RemoveSource(service.Sources[1].Id).Succeeded);
    }

    [Fact]
    public void AMissingFolder_StaysListed_AsMissing()
    {
        var gone = Path.Combine(_folder, "gone");

        var service = Service(Settings([new(gone)]));

        Assert.True(service.Sources[0].Missing);
        Assert.Equal(Strings.LibraryFolderMissing, service.Sources[0].Name);
        Assert.False(service.SavePart(service.Sources[0].Id, Battery("acme/bat-1", "x")).Succeeded);
    }

    [Fact]
    public void CreateSource_ChecksTheIdAndTheFolder()
    {
        var service = Service(Settings([]));
        var busy = Path.Combine(_folder, "busy");
        Directory.CreateDirectory(busy);
        File.WriteAllText(Path.Combine(busy, "note.txt"), "x");

        Assert.False(service.CreateSource(Path.Combine(_folder, "a"), "Not Valid", "A").Succeeded);
        Assert.False(service.CreateSource(busy, "user.busy", "Busy").Succeeded);
        Assert.False(service.CreateSource(Path.Combine(_folder, "b"), "dcad.base", "B").Succeeded); // the bundled id
        Assert.True(service.CreateSource(Path.Combine(_folder, "c"), "user.new", "New").Succeeded);
        Assert.Equal(("user.new", "New", "0.1.0"), (service.Sources[0].Id, service.Sources[0].Name, service.Sources[0].Version));
    }

    [Fact]
    public async Task AnOutsideWrite_IsSeen_AfterTheQuietTime()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        var id = PartId.Parse("acme/bat-9");

        WritePart(root, Battery(id.ToString(), "dropped in"));

        // Generous: the file watcher and the thread pool are slow while the whole suite runs in parallel; the loop ends
        // as soon as the part is seen.
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!service.Catalog.TryGetPart(id, out _) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.True(service.Catalog.TryGetPart(id, out _));
    }

    [Fact]
    public async Task Reloads_AskedWhileOneRuns_AreMerged()
    {
        var root = NewLibrary("personal", "user.me");
        var service = Service(Settings([new(root)]));
        var changes = 0;
        service.Changed += (_, _) => Interlocked.Increment(ref changes);

        var a = service.ReloadAsync();
        var b = service.ReloadAsync();
        var c = service.ReloadAsync();
        await Task.WhenAll(a, b, c);

        Assert.Same(a, b);
        Assert.Same(b, c);
        Assert.InRange(changes, 1, 2);
    }
}
