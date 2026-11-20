// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>CR-07, Step S2, CR-10: symbol-first drafting, the Symbol selection dialog (DL-09) and generic parts.</summary>
public sealed class SymbolFirstTests
{
    private static CatalogSelectionViewModel Tab(MainWindowViewModel vm) => SchematicPages.For(vm.Host).NewSymbolSelection()!;

    private static SymbolRef Id(CatalogRow row) => (SymbolRef)row.Key;

    private static MainWindowViewModel NewViewModel()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("test-proj", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        var vm = new MainWindowViewModel(new AppSettingsStore(path));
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
    public void TheDialog_ListsAllLibrarySymbols_WithPreviews()
    {
        var tab = Tab(NewViewModel());

        Assert.True(tab.Rows.Count >= 38, "45 bundled symbols minus the 7 that are not in the palette");
        Assert.DoesNotContain(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/ground-chassis"));
        Assert.DoesNotContain(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/terminal"));
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/alternator"));
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/starter-motor"));
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/emergency-stop"));
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/mosfet-n"));
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/sensor-temperature"));
        Assert.All(tab.Rows, s => Assert.NotNull(s.Thumbnail));
    }

    [AvaloniaFact]
    public void ARow_NamesTheDefaultPart_ThePlacingWillMake()
    {
        // MD-11: the relay coil places the generic micro relay, a template part (◇).
        var tab = Tab(NewViewModel());

        var coil = tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/relay-coil"));

        Assert.Equal("micro-relay-5pin · Generic ◇", coil.Subtitle);
        Assert.Contains(coil.Facts, f => f.Value == "micro-relay-5pin · Generic ◇");
    }

    [AvaloniaFact]
    public void Search_And_CategoryFilter_NarrowSymbols()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "emergency";
        Assert.Equal(SymbolRef.Parse("dcad.iec/emergency-stop"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = string.Empty;
        var fuseCategory = tab.Categories.FirstOrDefault(c => c.Value == PartCategory.Fuse);
        Assert.NotNull(fuseCategory);
        tab.SelectedCategory = fuseCategory;
        Assert.All(tab.Rows, s => Assert.Equal(PartCategory.Fuse, s.Category));
    }

    [AvaloniaFact]
    public void Search_FindsBySymbolNameInBothLanguages_AndByKeyword()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "cầu chì";
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.All(tab.Rows, s => Assert.Equal(PartCategory.Fuse, s.Category));

        tab.SearchText = "bulb";
        Assert.Equal(SymbolRef.Parse("dcad.iec/lamp"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = "Fusible LINK";
        Assert.Equal(SymbolRef.Parse("dcad.iec/fusible-link"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = "zzz";
        Assert.Empty(tab.Rows);
    }

    [AvaloniaFact]
    public void TheCategory_ComesFromTheSymbol_NotFromItsId()
    {
        var tab = Tab(NewViewModel());

        // "dcad.iec/resistor" has no 'fuse' in its id and is generic; "alternator" is generic, not guessed from the id.
        Assert.Equal(PartCategory.Generic, tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/alternator")).Category);
        Assert.Equal(PartCategory.Relay, tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/relay-coil")).Category);
    }

    [AvaloniaFact]
    public void TheRows_AreNamedInTheUiLanguage_AndSortedByThatName()
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("vi");
            var tab = Tab(NewViewModel());

            Assert.Equal("Cầu chì", tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/fuse")).Title);
            var names = tab.Rows.Select(s => s.Title).ToList();
            Assert.Equal(names.Order(StringComparer.Create(new System.Globalization.CultureInfo("vi"), ignoreCase: false)), names);

            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en");
            Assert.Equal("Fuse", Tab(NewViewModel()).Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/fuse")).Title);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = previous;
        }
    }

    [AvaloniaFact]
    public void AProjectSymbol_WinsOverTheCatalogCopy_AndPaletteFalseHidesIt()
    {
        var vm = NewViewModel();
        var fuse = new LibrarySymbol { Id = SymbolRef.Parse("dcad.iec/fuse"), Description = "Project fuse" };
        var hidden = new LibrarySymbol { Id = SymbolRef.Parse("my.ns/hidden"), Palette = false };
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "library"));
        var document = vm.Session.Store!.Current with
        {
            LocalSymbols = Dcad.Core.Collections.ValueDictionary.Create([
                new KeyValuePair<SymbolRef, LibrarySymbol>(fuse.Id, fuse),
                new KeyValuePair<SymbolRef, LibrarySymbol>(hidden.Id, hidden),
            ]),
        };
        vm.Session.Store = new DocumentStore(document, new CommandContext(library));

        var tab = Tab(vm);

        Assert.Single(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.Empty(tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/fuse")).Thumbnail!.Graphics); // the project's copy: no drawing
        Assert.DoesNotContain(tab.Rows, s => Id(s) == SymbolRef.Parse("my.ns/hidden"));
    }

    private static void Click(SheetEditorViewModel editor, double x, double y)
    {
        editor.PointerMove(new Point2(x, y));
        editor.PointerDown(new Point2(x, y));
        editor.PointerUp(new Point2(x, y));
    }

    [AvaloniaFact]
    public void PlacingSymbol_WithoutAValue_PlacesTheTemplate()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse")));
        Click(editor, 50, 50);

        var placed = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("F1", placed.Tag);
        Assert.Equal(PartId.Parse("generic/fuse-blade"), placed.PartId);
        Assert.Equal("Blade fuse", placed.Description);
        var symbol = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        Assert.Equal(placed.Id, symbol.DeviceId);
    }

    [AvaloniaFact]
    public void PlacingSymbol_WithAValue_PlacesTheDerivedPart_OnEveryClick()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20"));
        Click(editor, 50, 50);
        Click(editor, 100, 50);

        Assert.Equal(["F1", "F2"], store.Current.Devices.Values.Select(d => d.Tag).Order());
        Assert.All(store.Current.Devices.Values, d => Assert.Equal(PartId.Parse("generic/fuse-blade_20"), d.PartId));
        var part = store.Current.LocalParts[PartId.Parse("generic/fuse-blade_20")];
        Assert.Equal("20", part.Attributes["rating"]);
        Assert.All(part.Ports.Single().Pins, p => Assert.Equal(20, p.MaxCurrentA));
        Assert.Equal(PartId.Parse("generic/fuse-blade"), part.DerivedFrom);
        Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);

        Assert.True(store.Undo());
        Assert.Single(store.Current.Devices);
    }

    [AvaloniaFact]
    public void TheValueTypedInTheToolTab_IsUsed_AndABadOneChangesNothing()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"));
        var options = editor.PlacementOptions!.Symbol!;

        Assert.True(options.HasValue);
        Assert.Equal("A", options.Unit);
        options.ValueText = "15 A";
        options.CommitValue();
        Assert.Null(options.ValueError);
        Click(editor, 50, 50);
        Assert.Equal(PartId.Parse("generic/fuse-blade_15"), Assert.Single(store.Current.Devices.Values).PartId);

        options = editor.PlacementOptions!.Symbol!;
        options.ValueText = "4k7";
        options.CommitValue();
        Assert.Contains("'4k7'", options.ValueError, StringComparison.Ordinal);
        Click(editor, 100, 50);
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.All(store.Current.Devices.Values, d => Assert.Equal(PartId.Parse("generic/fuse-blade_15"), d.PartId));
    }

    [AvaloniaFact]
    public void TheLastValuePlaced_IsOfferedAgain()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        editor.Cancel();

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"));

        Assert.Equal("20", editor.PlacementOptions!.Symbol!.ValueText);
    }

    [AvaloniaFact]
    public void ASymbolNoTemplateClaims_PlacesItsPlainPart()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/ground-chassis")));
        Click(editor, 50, 50);

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal(PartId.Parse("local/dcad.iec.ground-chassis"), device.PartId);
        Assert.Single(store.Current.LocalParts[device.PartId].Ports.Single().Pins);
    }

    [AvaloniaFact]
    public void ARelayCoil_IsFollowedByItsContact_InHand_UntilTheDeviceIsComplete()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(editor, 50, 50);

        var relay = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("K1", relay.Tag);
        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), relay.PartId);
        var next = Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);
        Assert.Equal(relay.Id, next.DeviceId);
        Assert.Equal("contact", next.Variant);

        Click(editor, 100, 50);

        Assert.Single(store.Current.Devices);
        Assert.Equal(["coil", "contact"], store.Current.Sheets[editor.SheetId].Symbols.Values.Select(s => s.SymbolId).Order());
        var again = Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);
        Assert.Equal(default, again.DeviceId);
        Assert.Equal("coil", again.Variant);

        Assert.True(store.Undo());
        Assert.Equal(["coil"], store.Current.Sheets[editor.SheetId].Symbols.Values.Select(s => s.SymbolId));
        Assert.True(store.Undo());
        Assert.Empty(store.Current.Devices);
    }

    [AvaloniaFact]
    public void Esc_DuringAKit_GivesBackTheOriginalSymbol_AndASecondEscLeaves()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(editor, 50, 50);

        editor.Cancel();

        var back = Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);
        Assert.Equal(default, back.DeviceId);
        Assert.Equal("coil", back.Variant);

        editor.Cancel();

        Assert.IsNotType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);
    }

    [AvaloniaFact]
    public void WithoutThePlaceRemainingChoice_TheContactIsOfferedAsADeviceToComplete()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.SymbolDefaults.PlaceRemaining = false;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(editor, 50, 50);
        Assert.Equal(default, Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool).DeviceId);

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-changeover"));
        var options = editor.PlacementOptions!.Symbol!;

        Assert.Equal(2, options.DeviceChoices.Count);
        Assert.Equal("K1 · contact", options.SelectedDevice.Label);
        Click(editor, 100, 50);
        Assert.Single(store.Current.Devices);
        Assert.Equal(2, store.Current.Sheets[editor.SheetId].Symbols.Count);
    }

    [AvaloniaFact]
    public void TheDeviceCombo_CanChooseANewDeviceInstead()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.SymbolDefaults.PlaceRemaining = false;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(editor, 50, 50);
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-changeover"));

        editor.PlacementOptions!.Symbol!.SelectedDevice = editor.PlacementOptions!.Symbol!.DeviceChoices[0];
        Click(editor, 100, 50);

        Assert.Equal(["K1", "K2"], store.Current.Devices.Values.Select(d => d.Tag).Order());
    }

    [AvaloniaFact]
    public void ThePartCombo_OffersTheGenericPart_ThenEveryPartThatMapsTheSymbol_AndPlacesTheChosenOne()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/battery"), "12");
        var options = editor.PlacementOptions!.Symbol!;

        Assert.True(options.HasPartChoices);
        Assert.EndsWith("(default)", options.PartChoices[0].Label, StringComparison.Ordinal); // MD-11: the default part by its name
        var real = Assert.Single(options.PartChoices, c => c.Part?.Value == "generic/battery-12v-60ah");
        Assert.Equal("battery-12v-60ah · Generic", real.Label);

        options.SelectedPart = real;
        options = editor.PlacementOptions!.Symbol!;
        Assert.False(options.HasValue);
        Click(editor, 50, 50);

        Assert.Equal(PartId.Parse("generic/battery-12v-60ah"), Assert.Single(store.Current.Devices.Values).PartId);
    }

    [AvaloniaFact]
    public void ThePartCombo_CanReturnToTheGenericPart()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/battery"), "12");
        var options = editor.PlacementOptions!.Symbol!;
        options.SelectedPart = options.PartChoices.Single(c => c.Part?.Value == "generic/battery-12v-60ah");
        options = editor.PlacementOptions!.Symbol!;

        options.SelectedPart = options.PartChoices[0];
        Click(editor, 50, 50);

        Assert.Equal(PartId.Parse("generic/battery_12"), Assert.Single(store.Current.Devices.Values).PartId);
    }

    [AvaloniaFact]
    public void AGenericDevice_IsMarked_AndSelectedByGENERICPARTS()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/battery"), "12");
        var options = editor.PlacementOptions!.Symbol!;
        options.SelectedPart = options.PartChoices.Single(c => c.Part?.Value == "generic/battery-12v-60ah");
        Click(editor, 100, 50);
        editor.Cancel();

        SchematicPages.For(vm.Host).SelectGenericParts();

        var generic = Assert.Single(vm.Host.Selection.Devices);
        Assert.Equal("F1", store.Current.Devices[generic].Tag);
    }

    [AvaloniaFact]
    public void TheDesignTab_FiltersToDevicesWithNoRealPart_AndMarksThem()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/battery"), "12");
        var options = editor.PlacementOptions!.Symbol!;
        options.SelectedPart = options.PartChoices.Single(c => c.Part?.Value == "generic/battery-12v-60ah");
        Click(editor, 100, 50);
        var design = new DesignTabViewModel(vm.Host);

        design.Filter = DesignFilter.NoRealPart;

        var node = Assert.Single(design.Groups.SelectMany(g => g.Devices));
        Assert.True(node.IsGeneric);
        Assert.Equal("F1", node.Tag);
        Assert.Contains(Dcad.Modules.Schematic.SchematicStrings.DeviceNoRealPart, node.Tip, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheChangePartDialog_OpensFilteredToCompatibleParts()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        var device = Assert.Single(store.Current.Devices.Values);
        var offered = store.Current.LocalParts.Values.Concat(store.Context.Parts.Parts).DistinctBy(p => p.Id);

        var dialog = new Dcad.Modules.Schematic.Devices.ChangePartViewModel(store, device.Id, offered);

        Assert.True(dialog.CompatibleOnly);
        Assert.NotEmpty(dialog.Parts);
        Assert.All(dialog.Parts, p => Assert.Equal(PartCategory.Fuse, p.Category));
        dialog.CompatibleOnly = false;
        Assert.Contains(dialog.Parts, p => p.Category != PartCategory.Fuse);
    }

    [AvaloniaFact]
    public void CompatibleOnly_HidesARelayWithFewerContactsThanTheDeviceHasPlaced()
    {
        // MD-07: K1 is a 4CO relay with its coil and three contacts drawn; a 2CO relay cannot hold them.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", PartId = PartId.Parse("generic/relay-4co") })).Succeeded);
        foreach (var (role, x) in new[] { ("coil", 50.0), ("contact-1", 100.0), ("contact-2", 150.0), ("contact-3", 200.0) })
        {
            Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, SymbolId = role, Position = new Point2(x, 100) })).Succeeded);
        }

        var offered = store.Context.Parts.Parts.Where(p => p.Category == PartCategory.Relay);
        var dialog = new Dcad.Modules.Schematic.Devices.ChangePartViewModel(store, k1, offered);

        Assert.DoesNotContain(dialog.Parts, p => p.Id.Value == "generic/relay-2co");
        dialog.CompatibleOnly = false;
        Assert.Contains(dialog.Parts, p => p.Id.Value == "generic/relay-2co");
    }

    [AvaloniaFact]
    public void AssignPart_MatchesPiecesByFunction_AndSplitsWhatHasNoRoom()
    {
        // MD-10: micro relay K1 (coil + changeover drawn) → relay-2co: contact → contact-1; → relay-2no: no changeover, split.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", PartId = PartId.Parse("generic/micro-relay-5pin") })).Succeeded);
        var contact = SymbolInstanceId.New();
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, SymbolId = "coil", Position = new Point2(50, 100) })).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = contact, DeviceId = k1, SymbolId = "contact", Position = new Point2(100, 100) })).Succeeded);
        var offered = store.Context.Parts.Parts.Where(p => p.Category == PartCategory.Relay);

        var dialog = new Dcad.Modules.Schematic.Devices.ChangePartViewModel(store, k1, offered) { CompatibleOnly = false };
        dialog.SelectedPart = dialog.Parts.Single(p => p.Id.Value == "generic/relay-2co");
        Assert.Equal(["coil", "contact-1"], dialog.RoleRows.Select(r => r.SelectedNew));
        Assert.Equal("P.87", dialog.Rows.Single(r => r.OldPin.Pin == "87").SelectedNew);

        dialog.SelectedPart = dialog.Parts.Single(p => p.Id.Value == "generic/relay-2no");
        Assert.Equal(Dcad.Modules.Schematic.Devices.ChangePartViewModel.SplitChoice, dialog.RoleRows.Single(r => r.OldRole == "contact").SelectedNew);
        Assert.DoesNotContain(dialog.Rows, r => r.OldPin.Pin == "87a"); // leaves with the split
        dialog.ApplyCommand.Execute(null);

        Assert.Null(dialog.Error);
        var moved = store.Current.Sheets[editor.SheetId].Symbols[contact];
        Assert.NotEqual(k1, moved.DeviceId);
        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), store.Current.Devices[moved.DeviceId].PartId);
        Assert.Equal(PartId.Parse("generic/relay-2no"), store.Current.Devices[k1].PartId);
    }

    [AvaloniaFact]
    public void TheDeviceTree_ListsFreePieces_AndAFreePieceGoesInHand()
    {
        // MD-02: a 4CO relay with its coil drawn shows four free contacts; clicking one, then the page, places it.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", PartId = PartId.Parse("generic/relay-4co") })).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, SymbolId = "coil", Position = new Point2(50, 100) })).Succeeded);
        var design = new DesignTabViewModel(vm.Host) { Filter = DesignFilter.NotPlaced };

        var node = Assert.Single(design.Groups.SelectMany(g => g.Devices));
        Assert.Equal(4, node.FreeCount);
        Assert.Equal(DevicePlacement.Partial, node.Placement);
        Assert.Equal(5, node.Functions.Count);
        Assert.False(node.Functions[0].IsFree);
        var free = node.Functions.First(f => f.Role == "contact-2");
        Assert.True(free.IsFree);

        design.OpenFunctionCommand.Execute(free);
        Click(editor, 150, 100);

        Assert.Contains(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId == k1 && s.SymbolId == "contact-2");
        Assert.Equal(3, Assert.Single(design.Groups.SelectMany(g => g.Devices)).FreeCount);
    }

    [AvaloniaFact]
    public void TheDeviceTree_GroupsFreeChannels_AndPlacesTheIoSymbolOfTheirKind()
    {
        // MD-02, MD-14: an ECU's free pins are listed by I/O kind; a group goes in hand as the I/O symbol of that kind,
        // bound to the group's first channel.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var a1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = a1, Tag = "A1", PartId = PartId.Parse("generic/bcm-48") })).Succeeded);
        var design = new DesignTabViewModel(vm.Host);

        var node = Assert.Single(design.Groups.SelectMany(g => g.Devices));
        var lowSide = node.Functions.First(f => f.IsFree && f.IoKind == IoKind.LowSideOut);
        design.OpenFunctionCommand.Execute(lowSide);
        Click(editor, 150, 100);

        var placed = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId == a1);
        Assert.Equal(SymbolRef.Parse("dcad.iec/io-out-ls"), placed.Library);
        Assert.Equal(lowSide.Pins[0], placed.Binding["Q"]);
    }

    [AvaloniaFact]
    public void AContactDrawnFirst_JoinsTheRelay_AndItsProvisionalDeviceGoes()
    {
        // MD-03, D-50: symbol first (an NO contact from the Symbols tab), device later (join K1, a 4CO relay).
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", PartId = PartId.Parse("generic/relay-4co") })).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, SymbolId = "coil", Position = new Point2(50, 100) })).Succeeded);
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-no"));
        Click(editor, 150, 100);
        editor.Cancel();
        editor.Cancel();
        var loose = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId != k1);
        var provisional = loose.DeviceId;

        Assert.True(SchematicPages.For(vm.Host).JoinSymbol(editor.SheetId, loose.Id, k1));

        var joined = store.Current.Sheets[editor.SheetId].Symbols[loose.Id];
        Assert.Equal(k1, joined.DeviceId);
        Assert.Equal("contact-1", joined.SymbolId);
        Assert.False(store.Current.Devices.ContainsKey(provisional));
        Assert.True(store.Undo());
        Assert.True(store.Current.Devices.ContainsKey(provisional));
    }

    private static (MainWindowViewModel Vm, SheetEditorViewModel Editor, Dcad.Core.Commands.DocumentStore Store, DeviceId A1) WithBcm()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var a1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = a1, Tag = "A1", PartId = PartId.Parse("generic/bcm-48") })).Succeeded);
        return (vm, editor, store, a1);
    }

    [AvaloniaFact]
    public void ALowSideOutput_PlacedOnTheEcu_BindsTheNextFreeChannel_ClickAfterClick()
    {
        // MD-14, D-62: Tool tab ▸ Device = A1; each click binds the next free low-side output: X2.1, X2.2, X2.3.
        var (_, editor, store, a1) = WithBcm();
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/io-out-ls"));
        var options = editor.PlacementOptions!.Symbol!;
        var choice = Assert.Single(options.DeviceChoices, c => c.Device == a1);
        Assert.True(choice.Binds);
        options.SelectedDevice = choice;
        Assert.True(editor.PlacementOptions!.Symbol!.HasChannels);

        Click(editor, 100, 100);
        Click(editor, 100, 120);
        Click(editor, 100, 140);

        var bound = store.Current.Sheets[editor.SheetId].Symbols.Values.Where(s => s.DeviceId == a1).OrderBy(s => s.Binding["Q"].Pin, StringComparer.Ordinal).ToList();
        Assert.Equal(["1", "2", "3"], bound.Select(s => s.Binding["Q"].Pin));
        Assert.All(bound, s => Assert.Equal(SymbolRef.Parse("dcad.iec/io-out-ls"), s.Library));
        Assert.All(bound, s => Assert.Equal("X2", s.Binding["Q"].Port));
    }

    [AvaloniaFact]
    public void AnOutputDrawnFirst_JoinsTheEcu_ByBindingAFreeChannel()
    {
        // MD-14: no device chosen - a provisional io-point device; joining A1 binds it to A1's first free low-side output.
        var (vm, editor, store, a1) = WithBcm();
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/io-out-ls"));
        Click(editor, 100, 100);
        editor.Cancel();
        var loose = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        var provisional = loose.DeviceId;

        Assert.True(SchematicPages.For(vm.Host).JoinSymbol(editor.SheetId, loose.Id, a1));

        var bound = store.Current.Sheets[editor.SheetId].Symbols[loose.Id];
        Assert.Equal(a1, bound.DeviceId);
        Assert.Equal(new LocalPinRef("X2", "1"), bound.Binding["Q"]);
        Assert.False(store.Current.Devices.ContainsKey(provisional));
    }

    [AvaloniaFact]
    public void AFreeChannelInTheTree_GoesInHand_AsTheIoSymbolOfItsKind()
    {
        var (vm, editor, store, a1) = WithBcm();
        var design = new DesignTabViewModel(vm.Host);
        var node = Assert.Single(design.Groups.SelectMany(g => g.Devices));
        var digital = node.Functions.First(f => f.IsFree && f.IoKind == IoKind.DigitalIn);

        design.OpenFunctionCommand.Execute(digital);
        Click(editor, 100, 100);

        var placed = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        Assert.Equal(SymbolRef.Parse("dcad.iec/io-in-di"), placed.Library);
        Assert.Equal(digital.Pins[0], placed.Binding["I"]);
    }

    [AvaloniaFact]
    public void TheTexts_OfAValuedDevice_ShowTheValue_AndHidingItOrShowingAnotherIsRemembered()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        var symbol = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(symbols: [symbol.Id]), origin: null);
        PropertyFieldViewModel Row(string label) =>
            vm.Properties.Sections.Single(s => s.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesTexts).Fields.Single(f => f.Label == label);

        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.PropertiesYes, Row(Dcad.Modules.Schematic.SchematicStrings.TextValue).Value);
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.PropertiesNo, Row(Dcad.Modules.Schematic.SchematicStrings.TextPart).Value);
        Assert.NotNull(Row(Dcad.Modules.Schematic.SchematicStrings.TextPinNumbers));

        Row(Dcad.Modules.Schematic.SchematicStrings.TextValue).Value = Dcad.Modules.Schematic.SchematicStrings.PropertiesNo;
        Row(Dcad.Modules.Schematic.SchematicStrings.TextPart).Value = Dcad.Modules.Schematic.SchematicStrings.PropertiesYes;

        var after = store.Current.Sheets[editor.SheetId].Symbols[symbol.Id].Texts;
        Assert.False(after[TextField.Value].Shown);
        Assert.True(after[TextField.Part].Shown);
        Assert.Contains(editor.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>(), t => t.Field == TextField.Part);

        Row(Dcad.Modules.Schematic.SchematicStrings.TextValue).Value = Dcad.Modules.Schematic.SchematicStrings.PropertiesYes; // back to its default
        Assert.False(store.Current.Sheets[editor.SheetId].Symbols[symbol.Id].Texts.ContainsKey(TextField.Value));
    }

    [AvaloniaFact]
    public void EditInPlace_AValuedDevice_ChangesItsValue_ARefusedValueKeepsTheBoxOpen()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        var symbol = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        var before = store.Current.Devices[symbol.DeviceId].PartId;
        editor.State.ReplaceSelection([EntityRef.Of(symbol.Id)]);

        vm.CommandLine.Invoke("EDITTEXT"); // F2
        var box = editor.InPlaceEdit!;
        Assert.Equal(3, box.Fields.Count);
        Assert.Contains("20", box.Fields[2].Text, StringComparison.Ordinal);

        box.Fields[2].Text = "not a value";
        Assert.False(box.Apply());
        Assert.NotNull(box.Error);
        Assert.Same(box, editor.InPlaceEdit);

        box.Fields[2].Text = "15";
        Assert.True(box.Apply());
        var after = store.Current.Devices[symbol.DeviceId].PartId;
        Assert.NotEqual(before, after);
        Assert.Contains("15", after.Value, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AGroundSymbol_TakesItsOwnStyle_InProperties_OrFollowsTheProject()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        vm.CommandLine.Invoke("GND");
        vm.CommandLine.InputText = string.Empty;
        vm.CommandLine.SubmitCommand.Execute(null);
        Click(editor, 60, 60);
        var symbol = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(symbols: [symbol.Id]), origin: null);

        var project = Dcad.Modules.Schematic.SchematicStrings.Format(Dcad.Modules.Schematic.SchematicStrings.PropertiesGroundProject, Dcad.Modules.Schematic.SchematicStrings.GroundChassis);
        var field = vm.Properties.Sections.SelectMany(s => s.Fields).Single(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.PropertiesGroundStyle);
        Assert.Equal(project, field.Value);

        field.Value = Dcad.Modules.Schematic.SchematicStrings.GroundEarth;
        Assert.Equal("\"earth\"", store.Current.Sheets[editor.SheetId].Symbols[symbol.Id].Ext[GroundStyle.Key]);

        field.Value = project;
        Assert.False(store.Current.Sheets[editor.SheetId].Symbols[symbol.Id].Ext.ContainsKey(GroundStyle.Key));
    }

    [AvaloniaFact]
    public void DroppingASymbol_PlacesItOnTheSheet()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        var symbolRef = SymbolRef.Parse("dcad.iec/lamp");
        editor.Drop(new PlacementRef(Symbol: symbolRef), new Point2(75, 75));

        var lamp = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("E1", lamp.Tag);
        Assert.Equal(PartId.Parse("generic/lamp"), lamp.PartId);
    }

    [AvaloniaFact]
    public void ChangePart_AssignCommercialPart_PreservesDeviceAndUpdatesPart()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal(PartId.Parse("generic/fuse-blade_20"), device.PartId);

        var targetPart = PartId.Parse("generic/fuse-ato-10a");
        var pinMap = Dcad.Core.Collections.ValueDictionary.Create([
            new KeyValuePair<LocalPinRef, LocalPinRef>(new LocalPinRef("P", "1"), new LocalPinRef("P", "1")),
            new KeyValuePair<LocalPinRef, LocalPinRef>(new LocalPinRef("P", "2"), new LocalPinRef("P", "2")),
        ]);

        Assert.True(store.Execute(new ChangeDevicePart(device.Id, targetPart, pinMap)).Succeeded);
        Assert.Equal(targetPart, store.Current.Devices[device.Id].PartId);

        Assert.True(store.Undo());
        Assert.Equal(PartId.Parse("generic/fuse-blade_20"), store.Current.Devices[device.Id].PartId);
    }

    [AvaloniaFact]
    public void PropertiesViewModel_ShowsAndEditsTheValue()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "15");
        Click(editor, 50, 50);
        Click(editor, 100, 50);
        var f1 = store.Current.Devices.Values.Single(d => d.Tag == "F1");
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [f1.Id]), origin: null);

        var section = Assert.Single(vm.Properties.Sections);
        var field = section.Fields.FirstOrDefault(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnValue);
        Assert.NotNull(field);
        Assert.Equal("15 A", field.Value);

        field.Value = "25";

        Assert.Equal(PartId.Parse("generic/fuse-blade_25"), store.Current.Devices[f1.Id].PartId);
        Assert.Equal(PartId.Parse("generic/fuse-blade_15"), store.Current.Devices.Values.Single(d => d.Tag == "F2").PartId);
        Assert.Equal("25", store.Current.LocalParts[PartId.Parse("generic/fuse-blade_25")].Attributes["rating"]);

        Assert.True(store.Undo());
        Assert.Equal(PartId.Parse("generic/fuse-blade_15"), store.Current.Devices[f1.Id].PartId);

        field = vm.Properties.Sections.Single().Fields.First(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnValue);
        field.Value = string.Empty;
        Assert.Equal(PartId.Parse("generic/fuse-blade"), store.Current.Devices[f1.Id].PartId);
    }

    [AvaloniaFact]
    public void PropertiesViewModel_HasNoValueField_ForAPartThatTakesNone()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/motor"));
        Click(editor, 50, 50);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [Assert.Single(store.Current.Devices.Values).Id]), origin: null);

        Assert.DoesNotContain(vm.Properties.Sections.Single().Fields, f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnValue);
    }
}
