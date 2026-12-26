// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>DL-10, SY-18, SY-19, SY-20, CR-10: choosing a part in the Part selection dialog and placing it.</summary>
public sealed class PartSelectionTests
{
    private static CatalogSelectionViewModel Tab(MainWindowViewModel vm) => SchematicPages.For(vm.Host).Placing.NewPartSelection()!;

    private static PartId Id(CatalogRow row) => (PartId)row.Key;

    private static MainWindowViewModel NewViewModel(Dcad.App.Services.IDialogService? dialogs = null, Dcad.Sdk.Library.ILibraryService? libraries = null)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "tests", "TestLibrary"), Path.Combine(FindRepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var vm = new MainWindowViewModel(new AppSettingsStore(path), dialogs: dialogs, libraryService: libraries);
        vm.Session.Store = store;
        return vm;
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }

    [AvaloniaFact]
    public void TheDialog_ListsDeviceParts_WithoutHousings()
    {
        var tab = Tab(NewViewModel());

        Assert.Contains(tab.Rows, p => Id(p) == PartId.Parse("generic/micro-relay-5pin"));
        Assert.DoesNotContain(tab.Rows, p => p.Category == ProductGroupId.ConnectorHousing.Value);
    }

    [AvaloniaFact]
    public void Search_MatchesEveryTerm_AndTheCategoryNarrows()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "micro relay 280";
        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = string.Empty;
        tab.SelectedCategory = tab.Categories.Single(c => c.Value == ProductGroupId.Lamp.Value);
        Assert.All(tab.Rows, p => Assert.Equal(ProductGroupId.Lamp.Value, p.Category));
    }

    [AvaloniaFact]
    public void TheCategoryFilter_StartsWithAll()
    {
        var tab = Tab(NewViewModel());

        Assert.Null(tab.Categories[0].Value);
        Assert.Same(tab.Categories[0], tab.SelectedCategory);
    }

    [AvaloniaFact]
    public void EveryRow_HasAPreview()
    {
        Assert.All(Tab(NewViewModel()).Rows, p => Assert.NotNull(p.Thumbnail));
    }

    [AvaloniaFact]
    public void EachClick_MakesADeviceWithTheNextTag_OneUndoStepEach_UntilEsc()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var lamp = PartId.Parse("generic/lamp-h7-12v-55w");

        editor.UsePlacePart(lamp);
        editor.PointerMove(new Point2(50, 50));
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));
        editor.PointerDown(new Point2(100, 50));
        editor.PointerUp(new Point2(100, 50));

        Assert.Equal(["E1", "E2"], store.Current.Devices.Values.Select(d => d.Tag).Order());
        Assert.Equal("PLACEDEVICE", editor.ActiveToolName);

        editor.Cancel();
        Assert.Equal("SELECT", editor.ActiveToolName);

        store.Undo();
        Assert.Single(store.Current.Devices);
        store.Undo();
        Assert.Empty(store.Current.Devices);
    }

    [AvaloniaFact]
    public void DroppingAPart_PlacesItWhereItLands_AndStaysInHand()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;

        editor.Drop(new PlacementRef(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50));

        var symbol = vm.Session.Store!.Current.Sheets.Values.SelectMany(s => s.Symbols.Values).Single();
        Assert.Equal(new Point2(50, 50), symbol.Position);
        Assert.Equal("PLACEDEVICE", editor.ActiveToolName);
    }

    [AvaloniaFact]
    public void DroppingADevice_PlacesIt_AndTheToolEnds()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.Drop(new PlacementRef(Part: PartId.Parse("generic/micro-relay-5pin")), new Point2(50, 50));
        editor.Cancel();
        var device = vm.Session.Store!.Current.Devices.Keys.Single();

        editor.Drop(new PlacementRef(Device: device), new Point2(100, 50)); // its function not drawn yet

        Assert.Equal(2, vm.Session.Store!.Current.Sheets.Values.SelectMany(s => s.Symbols.Values).Count());
        Assert.Equal("SELECT", editor.ActiveToolName);
    }

    [AvaloniaFact]
    public void DroppingWhatTheProjectLacks_DoesNotClickWithTheRunningTool_AndSaysSo()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var messages = new List<EditorMessage>();
        editor.Message += (_, m) => messages.Add(m);
        var before = vm.Session.Store!.Current;
        editor.UseWire();

        editor.Drop(new PlacementRef(Part: PartId.Parse("nosuch/part")), new Point2(50, 50));
        editor.Drop(new PlacementRef(Device: DeviceId.New()), new Point2(50, 50));

        Assert.Same(before, vm.Session.Store!.Current);
        Assert.Equal("WIRE", editor.ActiveToolName);
        Assert.Equal(2, messages.Count);
    }

    [AvaloniaFact]
    public void DraggingOverThePage_ShowsThePreview_AndLeavingPutsItAway()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var before = vm.Session.Store!.Current;
        var lamp = PartId.Parse("generic/lamp-h7-12v-55w");

        Assert.True(editor.DragOver(new PlacementRef(Part: lamp), new Point2(50, 50)));
        Assert.NotNull(editor.State.Ghost);
        Assert.True(editor.DragOver(new PlacementRef(Part: lamp), new Point2(60, 50)));
        Assert.Equal(new Point2(60, 50), editor.State.Ghost!.Position);
        Assert.False(editor.DragOver(new PlacementRef(Part: PartId.Parse("nosuch/part")), new Point2(60, 50)));

        Assert.True(editor.DragOver(new PlacementRef(Part: lamp), new Point2(60, 50)));
        editor.DragLeft();

        Assert.Null(editor.State.Ghost);
        Assert.Equal("SELECT", editor.ActiveToolName);
        Assert.Same(before, vm.Session.Store!.Current);
    }

    [AvaloniaFact]
    public void PlaceAgain_FollowsADeviceMadeFromAPart()
    {
        var vm = NewViewModel();
        var pages = SchematicPages.For(vm.Host);

        pages.Active!.Drop(new PlacementRef(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50));

        Assert.Equal(vm.Session.Store!.Current.Devices.Keys.Single(), pages.LastPlacedDevice);
    }

    [AvaloniaFact]
    public void TheDialog_RemembersTheSearchAndTheLastPick()
    {
        var vm = NewViewModel();
        var lamp = PartId.Parse("generic/lamp-h7-12v-55w");
        var first = Tab(vm);
        first.SearchText = "lamp";
        first.SelectedRow = first.Rows.Single(r => Id(r) == lamp);
        first.AcceptCommand.Execute(null);
        Assert.Equal(lamp, first.Chosen);

        var second = Tab(vm);

        Assert.Equal("lamp", second.SearchText);
        Assert.Equal(lamp, Id(second.SelectedRow!));
        Assert.Null(second.Chosen);
    }

    [AvaloniaFact]
    public void ARowFromTheProject_CarriesTheProjectBadge()
    {
        var vm = NewViewModel();
        SchematicPages.For(vm.Host).Active!.Drop(new PlacementRef(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50)); // embeds it

        var row = Tab(vm).Rows.Single(r => Id(r) == PartId.Parse("generic/lamp-h7-12v-55w"));

        Assert.Equal("P", row.Badge);
        Assert.Contains(row.Facts, f => f.Value == row.BadgeTip);
    }

    [AvaloniaFact]
    public void PLACEPART_PlacesThePartChosenInTheDialog_AsANewDeviceInTheTree()
    {
        var lamp = PartId.Parse("generic/lamp-h7-12v-55w");
        var dialogs = new ChoosingDialogs(selection => selection.SelectedRow = selection.Rows.Single(r => Id(r) == lamp));
        var vm = NewViewModel(dialogs);
        var editor = SchematicPages.For(vm.Host).Active!;

        vm.CommandLine.Invoke("PLACEPART");
        Dispatcher.UIThread.RunJobs();
        editor.PointerMove(new Point2(50, 50));
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var device = Assert.Single(vm.Session.Store!.Current.Devices.Values);
        Assert.Equal(lamp, DeviceParts.MainId(device));
        var tree = new DesignTabViewModel(vm.Host);
        Assert.Contains(tree.Groups.SelectMany(g => g.Devices), d => d.Id == device.Id);
    }

    [AvaloniaFact]
    public void PLACEPART_WithAnId_PutsThatPartInHand_AsTheLibraryManagersPlaceDoes()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;

        vm.CommandLine.Invoke("PLACEPART generic/lamp-h7-12v-55w");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("PLACEDEVICE", editor.ActiveToolName);

        vm.CommandLine.Invoke("PLACEPART nonsense");
        Assert.Contains(vm.CommandLine.History, line => line.Contains("is not a part or symbol id", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void ACancelledDialog_PlacesNothing()
    {
        var vm = NewViewModel(new ChoosingDialogs(_ => { }, accept: false));
        var editor = SchematicPages.For(vm.Host).Active!;

        vm.CommandLine.Invoke("PLACEPART");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("SELECT", editor.ActiveToolName);
    }

    [AvaloniaFact]
    public void LIBRELOAD_ReadsTheLibrariesAgain_AndSaysWhatIsLoaded()
    {
        var libraries = new CountingLibraries();
        var vm = NewViewModel(libraries: libraries);

        vm.CommandLine.Invoke("LIBRELOAD");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, libraries.Reloads);
        Assert.Contains(vm.CommandLine.History, line => line.Contains("Libraries reloaded: 0 source(s)", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void TheOpenDialog_ReadsItsRowsAgain_WhenTheLibrariesChange_AndKeepsTheSearchAndPick()
    {
        var libraries = new CountingLibraries();
        CatalogRow? before = null;
        CatalogRow? after = null;
        var dialogs = new ChoosingDialogs(selection =>
        {
            selection.SearchText = "relay";
            selection.SelectedRow = selection.Rows[^1];
            before = selection.SelectedRow;
            libraries.RaiseChanged();
            after = selection.SelectedRow;
            Assert.Equal("relay", selection.SearchText);
        }, accept: false);
        var vm = NewViewModel(dialogs, libraries);

        vm.CommandLine.Invoke("PLACEPART");
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(before);
        Assert.NotSame(before, after);
        Assert.Equal(before!.Key, after!.Key);
    }

    [AvaloniaFact]
    public void Replace_FallsBackToAll_WhenTheCategoryIsGone_AndToTheFirstRow_WhenThePickIsGone()
    {
        var tab = Tab(NewViewModel());
        tab.SelectedCategory = tab.Categories.Single(c => c.Value == ProductGroupId.Lamp.Value);
        tab.SelectedRow = tab.Rows[0];
        var others = tab.Categories.Where(c => c.Value is { } v && v != ProductGroupId.Lamp.Value).Select(c => c.Value).ToHashSet();
        var all = SchematicPages.For(NewViewModel().Host).Placing.NewPartSelection()!;
        all.SearchText = string.Empty;
        all.SelectedCategory = all.Categories[0];
        var kept = all.Rows.Where(r => others.Contains(r.Category)).ToList();

        tab.Replace(kept);

        Assert.Null(tab.SelectedCategory?.Value);
        Assert.Equal(kept.Count, tab.Rows.Count);
        Assert.Same(tab.Rows[0], tab.SelectedRow);
    }

    /// <summary>A library service whose reloads are counted and whose Changed the test raises.</summary>
    private sealed class CountingLibraries : Dcad.Sdk.Library.ILibraryService
    {
        private readonly FixedLibraryService _inner = new(InMemoryPartCatalog.Empty);

        public event EventHandler? Changed;

        public int Reloads { get; private set; }

        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public IPartCatalog Catalog => _inner.Catalog;

        public IReadOnlyList<Dcad.Sdk.Library.LibrarySource> Sources => _inner.Sources;

        public IReadOnlyList<Dcad.Sdk.Library.LibraryProblem> Problems => _inner.Problems;

        public string? SourceOf(PartId id) => _inner.SourceOf(id);

        public string? SourceOf(SymbolRef id) => _inner.SourceOf(id);

        public IReadOnlyList<string> SourcesHaving(PartId id) => _inner.SourcesHaving(id);

        public Task ReloadAsync()
        {
            Reloads++;
            RaiseChanged();
            return Task.CompletedTask;
        }

        public Dcad.Sdk.Library.LibraryResult AddSource(string folder) => _inner.AddSource(folder);

        public Dcad.Sdk.Library.LibraryResult CreateSource(string folder, string id, string name) => _inner.CreateSource(folder, id, name);

        public Dcad.Sdk.Library.LibraryResult RemoveSource(string sourceId) => _inner.RemoveSource(sourceId);

        public Dcad.Sdk.Library.LibraryResult MoveSource(string sourceId, int newIndex) => _inner.MoveSource(sourceId, newIndex);

        public Dcad.Sdk.Library.LibraryResult SetEnabled(string sourceId, bool enabled) => _inner.SetEnabled(sourceId, enabled);

        public Dcad.Sdk.Library.LibraryResult SetReadOnly(string sourceId, bool readOnly) => _inner.SetReadOnly(sourceId, readOnly);

        public Dcad.Sdk.Library.LibraryResult SavePart(string sourceId, Part part) => _inner.SavePart(sourceId, part);

        public Dcad.Sdk.Library.LibraryResult DeletePart(string sourceId, PartId id) => _inner.DeletePart(sourceId, id);

        public Dcad.Sdk.Library.LibraryResult SaveSymbol(string sourceId, LibrarySymbol symbol) => _inner.SaveSymbol(sourceId, symbol);

        public Dcad.Sdk.Library.LibraryResult DeleteSymbol(string sourceId, SymbolRef id) => _inner.DeleteSymbol(sourceId, id);
    }

    [AvaloniaFact]
    public void CHANGEPART_ChoosesInThePartSelectionDialog_NarrowedToFittingParts_ThenPairsThePins()
    {
        var target = PartId.Parse("generic/relay-2co");
        var dialogs = new ChangePartDialogs(target);
        var vm = NewViewModel(dialogs);
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(PartId.Parse("generic/micro-relay-5pin")) })).Succeeded);
        vm.Host.Selection.SelectEntities([k1], []);

        vm.CommandLine.Invoke("CHANGEPART");
        Dispatcher.UIThread.RunJobs();

        Assert.True(dialogs.SawNarrow);
        Assert.False(dialogs.OfferedALamp); // a lamp cannot hold a relay's pieces: narrowed away
        Assert.Equal(target, DeviceParts.MainId(store.Current.Devices[k1]));
    }

    /// <summary>LB-11: the Part selection dialog first (the fitting parts only, then the target), then the pin pairing (OK).</summary>
    private sealed class ChangePartDialogs(PartId target) : Dcad.App.Services.IDialogService
    {
        public bool SawNarrow { get; private set; }

        public bool OfferedALamp { get; private set; }

        public Task ShowAsync(object dialog)
        {
            if (dialog is CatalogSelectionDialog { DataContext: CatalogSelectionViewModel selection })
            {
                SawNarrow = selection.HasNarrow && selection.NarrowOn;
                OfferedALamp = selection.Rows.Any(r => r.Category == ProductGroupId.Lamp.Value);
                selection.SearchText = string.Empty;
                selection.SelectedRow = selection.Rows.Single(r => Id(r) == target);
                selection.AcceptCommand.Execute(null);
            }
            else if (dialog is Dcad.Modules.Schematic.Devices.ChangePartDialog { DataContext: Dcad.Modules.Schematic.Devices.ChangePartViewModel mapping })
            {
                Assert.False(mapping.ShowsList);
                mapping.ConfirmDrop = true;
                mapping.ApplyCommand.Execute(null);
            }

            return Task.CompletedTask;
        }
    }

    /// <summary>Answers the selection dialog like a user: picks a row, then Place (or Cancel).</summary>
    private sealed class ChoosingDialogs(Action<CatalogSelectionViewModel> pick, bool accept = true) : Dcad.App.Services.IDialogService
    {
        public Task ShowAsync(object dialog)
        {
            var selection = Assert.IsType<CatalogSelectionViewModel>(Assert.IsType<CatalogSelectionDialog>(dialog).DataContext);
            pick(selection);
            if (accept)
            {
                selection.AcceptCommand.Execute(null);
            }

            return Task.CompletedTask;
        }
    }

    [Fact]
    public void APreviewWithNoRoom_HasNoScale()
    {
        Assert.Null(SymbolPreview.FitScale(new Avalonia.Size(10, 100), 10, 10)); // inside its 8 px padding
        Assert.Null(SymbolPreview.FitScale(new Avalonia.Size(100, 16), 10, 10));
        Assert.Equal(4, SymbolPreview.FitScale(new Avalonia.Size(56, 96), 10, 10));
    }

    [AvaloniaFact]
    public void ARow_IsTheOneTheEventHit_NotTheSelection()
    {
        var tab = Tab(NewViewModel());
        tab.SelectedRow = tab.Rows[0];
        var onARow = new Border { DataContext = tab.Rows[1] };
        var onTheScrollbar = new Border { DataContext = tab };

        Assert.Same(tab.Rows[1], RowDrag.RowAt<CatalogRow>(new RoutedEventArgs { Source = onARow }));
        Assert.Null(RowDrag.RowAt<CatalogRow>(new RoutedEventArgs { Source = onTheScrollbar }));
    }

    [AvaloniaFact]
    public void TheToolTab_FollowsThePlaceTool()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        Assert.False(vm.HasToolOptions);
        var propsLabel = vm.PropsTabLabel;

        editor.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));

        Assert.True(vm.HasToolOptions);
        Assert.NotEqual(propsLabel, vm.PropsTabLabel);
        var options = Assert.IsType<PlaceToolOptionsView>(vm.ToolOptions);
        Assert.Same(editor.PlacementOptions, options.DataContext);

        editor.Cancel();

        Assert.False(vm.HasToolOptions);
        Assert.Null(vm.ToolOptions);
        Assert.Equal(propsLabel, vm.PropsTabLabel);
    }

    [AvaloniaFact]
    public void TheToolTab_AndTheKeys_StayInStep()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));
        var options = editor.PlacementOptions!;
        Assert.Equal(["coil", "contact"], options.Variants);
        Assert.Equal("coil", options.SelectedVariant);

        editor.PlacementRotate();
        editor.PlacementNextVariant();
        Assert.Equal("90°", options.SelectedRotation);
        Assert.Equal("contact", options.SelectedVariant);

        options.SelectedRotation = "270°";
        options.SelectedVariant = "coil";
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var symbol = vm.Session.Store!.Current.Sheets.Values.SelectMany(s => s.Symbols.Values).Single();
        Assert.Equal(Rotation.R270, symbol.Rotation);
        Assert.Equal("coil", symbol.Function);
    }

    [AvaloniaFact]
    public void TheToolTab_NamesTheNewDevice_AndItsNextTagAfterEachClick()
    {
        var editor = SchematicPages.For(NewViewModel().Host).Active!;
        editor.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));
        var options = editor.PlacementOptions!;
        Assert.Contains("K1", options.Device, StringComparison.Ordinal);

        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        // CR-55: the contact of the relay just made is in hand; after it, the next relay.
        Assert.Contains("K1", editor.PlacementOptions!.Device, StringComparison.Ordinal);
        Assert.Equal("contact", editor.PlacementOptions.SelectedVariant);
        editor.PointerDown(new Point2(50, 80));
        editor.PointerUp(new Point2(50, 80));
        Assert.Contains("K2", editor.PlacementOptions!.Device, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void APick_WhileAZoomWindowRuns_ReachesTheToolThatWaits()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));
        var options = editor.PlacementOptions!;

        editor.UseZoomWindow();
        options.SelectedRotation = "90°";
        editor.Cancel(); // ends the window, not the place tool
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var symbol = vm.Session.Store!.Current.Sheets.Values.SelectMany(s => s.Symbols.Values).Single();
        Assert.Equal(Rotation.R90, symbol.Rotation);
    }

    [AvaloniaFact]
    public void TheHistoryTab_StaysOpen_WhenTheSameToolIsShownAgain()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));
        var view = vm.ToolOptions;
        vm.ShowHistoryTabCommand.Execute(null);

        editor.UseZoomWindow();
        editor.Cancel();

        Assert.True(vm.IsHistoryTabSelected);
        Assert.Same(view, vm.ToolOptions);
    }

    [AvaloniaFact]
    public void TheToolTab_Ends_WithTheProject()
    {
        var vm = NewViewModel();
        var pages = SchematicPages.For(vm.Host);
        pages.Active!.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));
        Assert.True(vm.HasToolOptions);

        vm.Session.Store = new DocumentStore(vm.Session.Store!.Current, vm.Session.Store.Context);

        Assert.False(vm.HasToolOptions);
    }

    [AvaloniaFact]
    public void ADropDownClosed_GivesThePlaceKeysBackToThePage()
    {
        var editor = SchematicPages.For(NewViewModel().Host).Active!;
        editor.UsePlacePart(PartId.Parse("generic/micro-relay-5pin"));
        var claimed = 0;
        editor.PlacementKeysClaimed += (_, _) => claimed++;
        var view = new PlaceToolOptionsView { DataContext = editor.PlacementOptions };
        var window = new Window { Content = view };
        window.Show();
        var combo = view.GetVisualDescendants().OfType<ComboBox>().Last();

        combo.IsDropDownOpen = true;
        Dispatcher.UIThread.RunJobs();
        combo.IsDropDownOpen = false;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, claimed);
    }

    [Fact]
    public void PlacementDrag_ReadsOnlyItsOwnText()
    {
        var id = DeviceId.New();

        Assert.Same(PlacementRef.None, PlacementText.Read(null));
        Assert.Same(PlacementRef.None, PlacementText.Read("hello"));
        Assert.Same(PlacementRef.None, PlacementText.Read("dcad-device:nope"));
        Assert.Same(PlacementRef.None, PlacementText.Read("dcad-part:NOT A PART"));
        Assert.Same(PlacementRef.None, PlacementText.Read($"dcad-device:{id.Value}|"));
        Assert.Equal(new PlacementRef(Device: id), PlacementText.Read($"dcad-device:{id.Value}"));
        Assert.Equal(new PlacementRef(Device: id, Role: "contact-1"), PlacementText.Read(PlacementText.Of(id, "contact-1")));
        Assert.Equal(PartId.Parse("a/b"), PlacementText.Read("dcad-part:a/b").Part);
        Assert.Equal(SymbolRef.Parse("dcad.iec/fuse"), PlacementText.Read("dcad-symbol:dcad.iec/fuse").Symbol);
    }
}
