// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Browser;
using Dcad.Modules.Library.Browser.Details;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Tests;

/// <summary>LB-04…LB-06, D-67, D-70: the regions work through the shared state only.</summary>
public sealed class LibraryManagerViewModelTests
{
    private static (LibraryManagerViewModel Vm, TestHost Host, FakeLibraryService Service) New()
    {
        var service = Samples.Service();
        var host = new TestHost(service);
        return (new LibraryManagerViewModel(host), host, service);
    }

    [Fact]
    public void D100_ChipsFilterTheList_OnePerGroup_AndTheCardsOrListChoiceIsKept()
    {
        var (vm, host, _) = New();
        Assert.False(vm.IsGallery); // CR-42: a table by default
        Assert.DoesNotContain(vm.Chips, c => c.Group != "status"); // CR-17: the categories are the tree's
        var complete = vm.Chips.Single(c => c.Token == "status:complete");
        var draft = vm.Chips.Single(c => c.Token == "status:draft");
        Assert.True(vm.IsAllStatus);

        vm.State.SearchText = "cat:relay";
        vm.ToggleChipCommand.Execute(complete);
        Assert.Equal("cat:relay status:complete", vm.State.SearchText);
        Assert.True(complete.IsOn);
        Assert.False(vm.IsAllStatus);
        Assert.All(vm.List.RowsShown, r => Assert.Equal(ProductGroupId.Relay.Value, r.Entry.Category));

        vm.ToggleChipCommand.Execute(draft); // one status at a time
        Assert.Equal("cat:relay status:draft", vm.State.SearchText);
        Assert.False(complete.IsOn);
        vm.ToggleChipCommand.Execute(vm.Chips.Single(c => c.Token == "is:attention"));
        Assert.Equal("cat:relay is:attention", vm.State.SearchText);

        vm.ClearStatusCommand.Execute(null); // All: the status terms go, the rest stays
        Assert.Equal("cat:relay", vm.State.SearchText);
        Assert.True(vm.IsAllStatus);

        vm.State.SearchText = "status:draft";
        vm.State.FavouritesOnly = true;
        Assert.True(vm.IsFiltered);
        vm.ClearFiltersCommand.Execute(null);
        Assert.False(vm.IsFiltered);
        Assert.Empty(vm.State.SearchText);

        vm.ShowCardsCommand.Execute(null);
        vm.ToggleTreeCommand.Execute(null);
        using var again = new LibraryManagerViewModel(host);
        Assert.True(again.IsGallery);
        Assert.False(again.IsTreeShown);
    }

    [Fact]
    public void D100_ACardDraggedOntoAPage_CarriesThePart_OnlyWhenPlaceWould()
    {
        var (vm, host, _) = New();
        Assert.All(vm.List.RowsShown, r => Assert.Null(vm.DragTextOf(r))); // no project open: nothing to place on
        host.Store = new DocumentStore(Dcad.Core.Model.ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), CommandContext.Default);

        var row = vm.List.RowsShown.First(r => r.Entry.Part is { } p && PartKinds.IsDevice(p) && !r.IsShadowed);
        Assert.Equal("dcad-part:" + row.Entry.Id, vm.DragTextOf(row));
        Assert.Equal(row.Entry.Id, Dcad.Sdk.Ui.PlacementText.Read(vm.DragTextOf(row)).Part?.Value);
        Assert.Null(vm.DragTextOf(null));
    }

    [Fact]
    public void D100_RecentlyUsed_ListsWhatWasPlaced_NewestFirst_AndIsKept()
    {
        var (vm, host, _) = New();
        host.Store = new DocumentStore(Dcad.Core.Model.ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), CommandContext.Default);
        var placeable = vm.List.RowsShown.Where(r => vm.DragTextOf(r) is not null).Take(2).ToList();
        Assert.Equal(2, placeable.Count);

        vm.State.Selected = placeable[0].Entry;
        vm.PlaceAction.Run();
        Assert.Empty(vm.State.Recent.Keys); // no page to place on: PLACEPART is refused, nothing counted
        Assert.True(host.Store.Execute(new Dcad.Core.Commands.Sheets.AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);

        vm.PlaceAction.Run();
        vm.State.RecentOnly = true;
        vm.Dropped(placeable[1]); // a drag counts once a page took it
        Assert.Equal([placeable[1].Entry.Key, placeable[0].Entry.Key], vm.List.RowsShown.Select(r => r.Entry.Key));

        // the part editor's Save and place records in the same list, and the open page shows it at once
        RecentlyUsed.For(host.Settings).Record(placeable[0].Entry.Kind, placeable[0].Entry.Id);
        Assert.Equal([placeable[0].Entry.Key, placeable[1].Entry.Key], vm.List.RowsShown.Select(r => r.Entry.Key));
        vm.Dispose();

        var settings = new InMemoryModuleSettings();
        settings.Set(RecentlyUsed.SettingsKey, host.Settings.Get(RecentlyUsed.SettingsKey, Array.Empty<string>()));
        Assert.Equal(0, RecentlyUsed.For(settings).RankOf(placeable[0].Entry)); // kept in the settings
    }

    [Fact]
    public void PickingANode_FiltersTheList_AndTheDetailsFollowTheSelection()
    {
        var (vm, _, _) = New();

        vm.Tree.SelectedLibrary = vm.Tree.Libraries.Single(n => n.Label == "ACME vehicle");
        vm.Tree.SelectedNode = vm.Tree.Nodes.Single(c => c.Data.Scope.Category == ProductGroupId.Relay.Value);

        var row = Assert.Single(vm.List.RowsShown);
        Assert.Equal("RX-12-5", row.Title);
        Assert.Same(row, vm.List.SelectedRow);
        Assert.Equal("RX-12-5", vm.Details.Title);
        Assert.Equal(["general", "pins", "functions", "attributes", "used"], vm.Details.Sections.Select(s => s.Id));
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ReadOnlySource, "ACME vehicle"), vm.Details.Banner);
        Assert.Equal("ACME vehicle  ›  " + vm.State.Index.CategoryName(ProductGroupId.Relay.Value), vm.List.ScopeText);
    }

    [Fact]
    public void AHiddenCopy_SaysWhichLibraryHidesIt()
    {
        var (vm, _, _) = New();

        vm.Tree.SelectedLibrary = vm.Tree.Libraries.Single(n => n.Label == "dcad base");
        vm.List.SelectedRow = vm.List.RowsShown.Single(r => r.Entry.Id == "generic/fuse-10a");

        Assert.True(vm.List.SelectedRow.IsShadowed);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.HiddenBy, "ACME vehicle"), vm.Details.Banner);
    }

    [Fact]
    public void TheTabShown_StaysWhenAnotherRowIsSelected()
    {
        var (vm, _, _) = New();
        vm.Details.SelectedSection = vm.Details.Sections.Single(s => s.Id == "pins");

        vm.List.SelectedRow = vm.List.RowsShown.First(r => r.Entry != vm.State.Selected);

        Assert.Equal("pins", vm.Details.SelectedSection?.Id);
    }

    [Fact]
    public void ALibraryChange_RebuildsTheIndex_AndKeepsTheSelectedRow()
    {
        var (vm, _, service) = New();
        vm.List.SelectedRow = vm.List.RowsShown.Single(r => r.Entry.Id == "user/horn");

        service.Raise();

        Assert.Equal("user/horn", vm.List.SelectedRow?.Entry.Id);
        Assert.Equal("horn-twin", vm.Details.Title);
    }

    [Fact]
    public void AHiddenTab_CatchesUpWhenShown()
    {
        var (vm, _, service) = New();
        vm.IsShown = false;
        var before = vm.State.Index;

        service.Raise();
        Assert.Same(before, vm.State.Index);

        vm.IsShown = true;
        Assert.NotSame(before, vm.State.Index);
    }

    [Fact]
    public void Favourites_FilterTheList_AndAreKeptInTheModuleSettings()
    {
        var (vm, host, _) = New();
        var horn = vm.List.RowsShown.Single(r => r.Entry.Id == "user/horn");

        vm.List.ToggleFavouriteCommand.Execute(horn);
        vm.ToggleFavouritesOnlyCommand.Execute(null);

        Assert.Equal(["user/horn"], vm.List.RowsShown.Select(r => r.Entry.Id));
        Assert.Contains("part|user/horn", host.Settings.Read(Favourites.SettingsKey), StringComparison.Ordinal);
        using var again = new LibraryManagerViewModel(host);
        Assert.True(again.List.RowsShown.Single(r => r.Entry.Id == "user/horn").IsFavourite);
    }

    [Fact]
    public void UsedIn_ListsTheProjectsDevices_AndAClickShowsThem()
    {
        var (vm, host, service) = New();
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(service.Catalog));
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(PartId.Parse("acme/relay-xyz")) })).Succeeded);
        host.Store = store;
        vm.State.SearchText = "relay";

        var used = Assert.IsType<UsedInSection>(vm.Details.Sections.Single(s => s.Id == "used"));
        var row = Assert.Single(used.Rows);
        Assert.Equal("K1", row.Tag);
        Assert.Equal(LibraryStrings.NotPlaced, row.Where);

        used.ShowCommand.Execute(row);
        Assert.Equal([k1], host.Devices);
        Assert.Equal(1, host.Reveals);
    }

    [Fact]
    public void Symbols_AreAnotherKind_WithTheirOwnTabs()
    {
        var service = Samples.Service();
        service.Catalog = new InMemoryPartCatalog(service.Catalog.Parts, [new LibrarySymbol { Id = SymbolRef.Parse("dcad.iec/fuse"), SourceLibrary = "dcad.base" }]);
        using var vm = new LibraryManagerViewModel(new TestHost(service));

        vm.IsSymbols = true;

        Assert.Equal(EntryKind.Symbol, vm.State.Kind);
        Assert.Equal("dcad.iec/fuse", Assert.Single(vm.List.RowsShown).Entry.Id);
        Assert.Equal(["general", "usedby"], vm.Details.Sections.Select(s => s.Id));
        Assert.Equal(LibraryStrings.ColumnSymbolName, vm.List.TitleHeader);
    }

    [Fact]
    public void Sources_OpensSettingsOnTheLibrariesPage()
    {
        var (vm, host, _) = New();

        vm.OpenSourcesCommand.Execute(null);

        Assert.Equal(["settings:library.sources"], host.Opened);
    }
}
