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
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>DL-10, SY-18, SY-19, SY-20, CR-10: choosing a part in the Part selection dialog and placing it.</summary>
public sealed class PartSelectionTests
{
    private static CatalogSelectionViewModel Tab(MainWindowViewModel vm) => SchematicPages.For(vm.Host).NewPartSelection()!;

    private static PartId Id(CatalogRow row) => (PartId)row.Key;

    private static MainWindowViewModel NewViewModel(Dcad.App.Services.IDialogService? dialogs = null)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        var vm = new MainWindowViewModel(new AppSettingsStore(path), dialogs: dialogs);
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
    public void TheDialog_ListsDeviceParts_WithoutHousingsOrDynamicParts()
    {
        var tab = Tab(NewViewModel());

        Assert.Contains(tab.Rows, p => Id(p) == PartId.Parse("generic/micro-relay-5pin"));
        Assert.Contains(tab.Rows, p => Id(p) == PartId.Parse("dcad/generic-2pin"));
        Assert.DoesNotContain(tab.Rows, p => p.Category == PartCategory.ConnectorHousing);
        Assert.DoesNotContain(tab.Rows, p => Id(p) == BuiltInParts.GroundPoint); // a dynamic port: New device asks its pin count
    }

    [AvaloniaFact]
    public void Search_MatchesEveryTerm_AndTheCategoryNarrows()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "micro relay 280";
        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = string.Empty;
        tab.SelectedCategory = tab.Categories.Single(c => c.Value == PartCategory.Lamp);
        Assert.All(tab.Rows, p => Assert.Equal(PartCategory.Lamp, p.Category));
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

        editor.Drop(new PlacementPayload(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50));

        var symbol = vm.Session.Store!.Current.Sheets.Values.SelectMany(s => s.Symbols.Values).Single();
        Assert.Equal(new Point2(50, 50), symbol.Position);
        Assert.Equal("PLACEDEVICE", editor.ActiveToolName);
    }

    [AvaloniaFact]
    public void DroppingADevice_PlacesIt_AndTheToolEnds()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.Drop(new PlacementPayload(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50));
        editor.Cancel();
        var device = vm.Session.Store!.Current.Devices.Keys.Single();

        editor.Drop(new PlacementPayload(Device: device), new Point2(100, 50));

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

        editor.Drop(new PlacementPayload(Part: PartId.Parse("nosuch/part")), new Point2(50, 50));
        editor.Drop(new PlacementPayload(Device: DeviceId.New()), new Point2(50, 50));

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

        Assert.True(editor.DragOver(new PlacementPayload(Part: lamp), new Point2(50, 50)));
        Assert.NotNull(editor.State.Ghost);
        Assert.True(editor.DragOver(new PlacementPayload(Part: lamp), new Point2(60, 50)));
        Assert.Equal(new Point2(60, 50), editor.State.Ghost!.Position);
        Assert.False(editor.DragOver(new PlacementPayload(Part: PartId.Parse("nosuch/part")), new Point2(60, 50)));

        Assert.True(editor.DragOver(new PlacementPayload(Part: lamp), new Point2(60, 50)));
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

        pages.Active!.Drop(new PlacementPayload(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50));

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
        SchematicPages.For(vm.Host).Active!.Drop(new PlacementPayload(Part: PartId.Parse("generic/lamp-h7-12v-55w")), new Point2(50, 50)); // embeds it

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
        Assert.Equal(lamp, device.PartId);
        var tree = new DesignTabViewModel(vm.Host);
        Assert.Contains(tree.Groups.SelectMany(g => g.Devices), d => d.Id == device.Id);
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

        Assert.Same(tab.Rows[1], PlacementDrag.RowAt<CatalogRow>(new RoutedEventArgs { Source = onARow }));
        Assert.Null(PlacementDrag.RowAt<CatalogRow>(new RoutedEventArgs { Source = onTheScrollbar }));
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
        Assert.Equal("coil", symbol.SymbolId);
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

        Assert.Same(options, editor.PlacementOptions);
        Assert.Contains("K2", options.Device, StringComparison.Ordinal);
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

        Assert.Same(PlacementPayload.None, PlacementDrag.Read(null));
        Assert.Same(PlacementPayload.None, PlacementDrag.Read("hello"));
        Assert.Same(PlacementPayload.None, PlacementDrag.Read("dcad-device:nope"));
        Assert.Same(PlacementPayload.None, PlacementDrag.Read("dcad-part:NOT A PART"));
        Assert.Same(PlacementPayload.None, PlacementDrag.Read($"dcad-device:{id.Value}|"));
        Assert.Equal(new PlacementPayload(Device: id), PlacementDrag.Read($"dcad-device:{id.Value}"));
        Assert.Equal(new PlacementPayload(Device: id, Role: "contact-1"), PlacementDrag.Read(PlacementDrag.TextOf(id, "contact-1")));
        Assert.Equal(PartId.Parse("a/b"), PlacementDrag.Read("dcad-part:a/b").Part);
        Assert.Equal(SymbolRef.Parse("dcad.iec/fuse"), PlacementDrag.Read("dcad-symbol:dcad.iec/fuse").Symbol);
    }
}
