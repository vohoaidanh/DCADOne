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
    private static CatalogSelectionViewModel Tab(MainWindowViewModel vm) => SchematicPages.For(vm.Host).Placing.NewSymbolSelection()!;

    private static SymbolRef Id(CatalogRow row) => (SymbolRef)row.Key;

    private static MainWindowViewModel NewViewModel()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "tests", "TestLibrary"), Path.Combine(FindRepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("test-proj", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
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

        Assert.True(tab.Rows.Count >= 38, "45 bundled symbols minus those that are not in the palette");
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/ground-chassis")); // CR-55: picked like any other, placed as GROUND does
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
    public void ARow_SaysWhatTheSymbolIs_AndNamesNoPart()
    {
        // ADR 0023 §3: placing a symbol alone makes a device with no part, so a row names none.
        var tab = Tab(NewViewModel());

        var coil = tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/relay-coil"));

        Assert.Equal("Relay coil", coil.Subtitle);
        Assert.DoesNotContain(coil.Facts, f => f.Value.Contains("micro-relay", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Search_And_CategoryFilter_NarrowSymbols()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "emergency";
        Assert.Equal(SymbolRef.Parse("dcad.iec/emergency-stop"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = string.Empty;
        var fuseCategory = tab.Categories.FirstOrDefault(c => c.Value == "dcad/protection"); // CR-40
        Assert.NotNull(fuseCategory);
        tab.SelectedCategory = fuseCategory;
        Assert.All(tab.Rows, s => Assert.Equal("dcad/protection", s.Category));
    }

    [AvaloniaFact]
    public void Search_FindsBySymbolNameInBothLanguages_AndByKeyword()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "cầu chì";
        Assert.Contains(tab.Rows, s => Id(s) == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.All(tab.Rows, s => Assert.Equal("dcad/protection", s.Category));

        tab.SearchText = "bulb";
        Assert.Equal([SymbolRef.Parse("dcad.iec/lamp"), SymbolRef.Parse("dcad.iec/lamp-dual")], tab.Rows.Select(Id).Order());

        tab.SearchText = "Fusible LINK";
        Assert.Equal(SymbolRef.Parse("dcad.iec/fusible-link"), Id(Assert.Single(tab.Rows)));

        tab.SearchText = "zzz";
        Assert.Empty(tab.Rows);
    }

    [AvaloniaFact]
    public void TheCategory_ComesFromTheSymbolsBlock_NotFromItsId()
    {
        var tab = Tab(NewViewModel());

        // CR-40: the library places the block the symbol draws, never guessed from the id.
        Assert.Equal("dcad/supply-sources", tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/alternator")).Category);
        Assert.Equal("dcad/relays-coils", tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/relay-coil")).Category);
    }

    [AvaloniaFact]
    public void TheRows_AreNamedInTheUiLanguage_AndSortedByFunctionTypeThenName()
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("vi");
            var tab = Tab(NewViewModel());

            Assert.Equal("Cầu chì", tab.Rows.Single(s => Id(s) == SymbolRef.Parse("dcad.iec/fuse")).Title);

            // P8: a block's symbols stand together, by the block's name, then the symbol's.
            var order = StringComparer.Create(new System.Globalization.CultureInfo("vi"), ignoreCase: false);
            var keys = tab.Rows
                .Select(s => (Type: s.Facts.Single(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.FactFunction).Value, Name: s.Title))
                .Select(k => (Type: k.Type[..k.Type.LastIndexOf(" (", StringComparison.Ordinal)], k.Name)) // without the group, which comes last
                .ToList();
            Assert.Equal(keys.OrderBy(k => k.Type, order).ThenBy(k => k.Name, order), keys);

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
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "tests", "TestLibrary"), Path.Combine(FindRepoRoot(), "library"));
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
    public void PlacingSymbol_WithoutAValue_PlacesADeviceWithNoPart_AndOneFunctionOfItsBlock()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse")));
        Click(editor, 50, 50);

        var placed = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("F1", placed.Tag);
        Assert.Empty(placed.Parts);
        var function = Assert.Single(placed.Functions);
        Assert.Equal(("fuse", FunctionTypeId.Parse("dcad/fuse")), (function.Key, function.Value.Type));
        var symbol = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        Assert.Equal((placed.Id, "fuse", SymbolRef.Parse("dcad.iec/fuse")), (symbol.DeviceId, symbol.Function, symbol.Symbol));
        Assert.True(store.Current.LocalSymbols.ContainsKey(SymbolRef.Parse("dcad.iec/fuse")));
    }

    [AvaloniaFact]
    public void PlacingSymbol_WithAValue_GivesItToTheFunction_OnEveryClick()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20"));
        Click(editor, 50, 50);
        Click(editor, 100, 50);

        Assert.Equal(["F1", "F2"], store.Current.Devices.Values.Select(d => d.Tag).Order());
        Assert.All(store.Current.Devices.Values, d => Assert.Equal("20", d.Functions["fuse"].Values["rating"]));
        Assert.Empty(store.Current.LocalParts);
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
        Assert.Equal("15", Assert.Single(store.Current.Devices.Values).Functions["fuse"].Values["rating"]);

        options = editor.PlacementOptions!.Symbol!;
        options.ValueText = "4k7";
        options.CommitValue();
        Assert.Contains("'4k7'", options.ValueError, StringComparison.Ordinal);
        Click(editor, 100, 50);
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.All(store.Current.Devices.Values, d => Assert.Equal("15", d.Functions["fuse"].Values["rating"]));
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
    public void AGroundSymbol_PlacesAGroundPoint_WithNoPart()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/ground-chassis")));
        Click(editor, 50, 50);

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Empty(device.Parts);
        Assert.True(ConnectionDevices.Is(device, FunctionTypes.GroundPoint));
        Assert.Single(DevicePins.Of(store.Current, store.Context.Parts, device));
    }

    /// <summary>The symbol in hand with a real part chosen in the Tool tab's Part combo (SF-07).</summary>
    private static void UseWithPart(SheetEditorViewModel editor, string symbol, string part)
    {
        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse(symbol)));
        var options = editor.PlacementOptions!.Symbol!;
        options.SelectedPart = options.PartChoices.Single(c => c.Part?.Value == part);
    }

    [AvaloniaFact]
    public void ARelayCoil_IsFollowedByItsContact_InHand_UntilTheDeviceIsComplete()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        UseWithPart(editor, "dcad.iec/relay-coil", "generic/micro-relay-5pin");
        Click(editor, 50, 50);

        var relay = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("K1", relay.Tag);
        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), DeviceParts.MainId(relay));
        var next = Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);
        Assert.Equal(relay.Id, next.DeviceId);
        Assert.Equal("contact", next.Variant);

        Click(editor, 100, 50);

        Assert.Single(store.Current.Devices);
        Assert.Equal(["coil", "contact"], store.Current.Sheets[editor.SheetId].Symbols.Values.Select(s => s.Function).Order());
        var again = Assert.IsType<Dcad.Canvas.Tools.PlaceSymbolTool>(editor.ActiveTool);
        Assert.Equal(default, again.DeviceId);
        Assert.Equal("coil", again.Variant);

        Assert.True(store.Undo());
        Assert.Equal(["coil"], store.Current.Sheets[editor.SheetId].Symbols.Values.Select(s => s.Function));
        Assert.True(store.Undo());
        Assert.Empty(store.Current.Devices);
    }

    [AvaloniaFact]
    public void Esc_DuringAKit_GivesBackTheOriginalSymbol_AndASecondEscLeaves()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        UseWithPart(editor, "dcad.iec/relay-coil", "generic/micro-relay-5pin");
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
        UseWithPart(editor, "dcad.iec/relay-coil", "generic/micro-relay-5pin");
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
        UseWithPart(editor, "dcad.iec/relay-coil", "generic/micro-relay-5pin");
        Click(editor, 50, 50);
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-changeover"));

        editor.PlacementOptions!.Symbol!.SelectedDevice = editor.PlacementOptions!.Symbol!.DeviceChoices[0];
        Click(editor, 100, 50);

        Assert.Equal(["K1", "K2"], store.Current.Devices.Values.Select(d => d.Tag).Order());
    }

    [AvaloniaFact]
    public void ThePartCombo_OffersNoPart_ThenEveryPartThatMapsTheSymbol_AndPlacesTheChosenOne()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/battery"), "12");
        var options = editor.PlacementOptions!.Symbol!;

        Assert.True(options.HasPartChoices);
        Assert.Equal((null, Dcad.Modules.Schematic.SchematicStrings.ToolOptionNoPart), (options.PartChoices[0].Part, options.PartChoices[0].Label));
        var real = Assert.Single(options.PartChoices, c => c.Part?.Value == "generic/battery-12v-60ah");
        Assert.Equal("battery-12v-60ah · Generic", real.Label);

        options.SelectedPart = real;
        options = editor.PlacementOptions!.Symbol!;
        Assert.False(options.HasValue);
        Click(editor, 50, 50);

        Assert.Equal(PartId.Parse("generic/battery-12v-60ah"), DeviceParts.MainId(Assert.Single(store.Current.Devices.Values)));
    }

    [AvaloniaFact]
    public void ThePartCombo_CanReturnToNoPart()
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

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Empty(device.Parts);
        Assert.Equal("12", device.Functions["battery"].Values["voltage"]);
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

        SchematicPages.For(vm.Host).Checks.SelectGenericParts();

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
        Assert.All(dialog.Parts, p => Assert.True(p.Group.IsWithin(ProductGroupId.Fuse), p.Id.Value));
        dialog.CompatibleOnly = false;
        Assert.Contains(dialog.Parts, p => !p.Group.IsWithin(ProductGroupId.Fuse));
    }

    [AvaloniaFact]
    public void CompatibleOnly_HidesARelayWithFewerContactsThanTheDeviceHasPlaced()
    {
        // MD-07: K1 is a 4CO relay with its coil and three contacts drawn; a 2CO relay cannot hold them.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(PartId.Parse("generic/relay-4co")) })).Succeeded);
        foreach (var (role, x) in new[] { ("coil", 50.0), ("contact-1", 100.0), ("contact-2", 150.0), ("contact-3", 200.0) })
        {
            Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, Function = role, Position = new Point2(x, 100) })).Succeeded);
        }

        var offered = store.Context.Parts.Parts.Where(p => p.Group == ProductGroupId.Relay);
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
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(PartId.Parse("generic/micro-relay-5pin")) })).Succeeded);
        var contact = SymbolInstanceId.New();
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, Function = "coil", Position = new Point2(50, 100) })).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = contact, DeviceId = k1, Function = "contact", Position = new Point2(100, 100) })).Succeeded);
        var offered = store.Context.Parts.Parts.Where(p => p.Group == ProductGroupId.Relay);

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
        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), DeviceParts.MainId(store.Current.Devices[moved.DeviceId]));
        Assert.Equal(PartId.Parse("generic/relay-2no"), DeviceParts.MainId(store.Current.Devices[k1]));
    }

    [AvaloniaFact]
    public void TheDeviceTree_ListsFreePieces_AndAFreePieceGoesInHand()
    {
        // MD-02: a 4CO relay with its coil drawn shows four free contacts; clicking one, then the page, places it.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(PartId.Parse("generic/relay-4co")) })).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, Function = "coil", Position = new Point2(50, 100) })).Succeeded);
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

        Assert.Contains(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId == k1 && s.Function == "contact-2");
        Assert.Equal(3, Assert.Single(design.Groups.SelectMany(g => g.Devices)).FreeCount);
    }

    [AvaloniaFact]
    public void TheDeviceTree_ListsTheEcusChannels_AsItsFunctions_AndPlacesOne()
    {
        // ADR 0023 (owner, 2026-12-06): an ECU part lists a function per channel; the tree lists them free until drawn.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var a1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = a1, Tag = "A1", Parts = DeviceParts.Only(PartId.Parse("generic/bcm-48")) })).Succeeded);
        var design = new DesignTabViewModel(vm.Host);

        var node = Assert.Single(design.Groups.SelectMany(g => g.Devices));
        var lowSide = node.Functions.First(f => f.IsFree && f.Role == "ls1");
        design.OpenFunctionCommand.Execute(lowSide);
        Click(editor, 150, 100);

        var placed = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId == a1);
        Assert.Equal("ls1", placed.Only);
    }

    [AvaloniaFact]
    public void AContactDrawnFirst_JoinsTheRelay_AndItsProvisionalDeviceGoes()
    {
        // MD-03, D-50: symbol first (an NO contact from the Symbols tab), device later (join K1, a 4CO relay).
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(PartId.Parse("generic/relay-4co")) })).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(editor.SheetId, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = k1, Function = "coil", Position = new Point2(50, 100) })).Succeeded);
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-no"));
        Click(editor, 150, 100);
        editor.Cancel();
        editor.Cancel();
        var loose = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId != k1);
        var provisional = loose.DeviceId;

        Assert.True(SchematicPages.For(vm.Host).Devices.JoinSymbol(editor.SheetId, loose.Id, k1));

        var joined = store.Current.Sheets[editor.SheetId].Symbols[loose.Id];
        Assert.Equal(k1, joined.DeviceId);
        Assert.Equal("contact-1", joined.Function);
        Assert.False(store.Current.Devices.ContainsKey(provisional));
        Assert.True(store.Undo());
        Assert.True(store.Current.Devices.ContainsKey(provisional));
    }

    [AvaloniaFact]
    public void AContact_AddedToACoilWithNoPart_IsAFunctionOfThatDevice_ButTheNextCoilIsANewDevice()
    {
        // ADR 0023 §3 (EPLAN): same tag, same device - a device with no part takes another function of the symbol's block.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(editor, 50, 100);
        var k1 = Assert.Single(store.Current.Devices.Values).Id;
        Click(editor, 100, 100); // the coil in hand again: a new device, never the last one's second coil
        Assert.Equal(2, store.Current.Devices.Count);
        editor.Cancel();

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-no"));
        var options = editor.PlacementOptions!.Symbol!;
        Assert.True(options.SelectedDevice.Adds); // CR-55: a relay without a contact is expected to take it - the coil drawn last; another is chosen here
        Assert.NotEqual(k1, options.SelectedDevice.Device);
        options.SelectedDevice = options.DeviceChoices.Single(c => c.Adds && c.Device == k1);
        Click(editor, 150, 100);

        var device = store.Current.Devices[k1];
        Assert.Empty(device.Parts);
        Assert.Equal(2, device.Functions.Count);
        Assert.Equal(2, store.Current.Sheets[editor.SheetId].Symbols.Values.Count(s => s.DeviceId == k1));
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.True(store.Undo());
        Assert.Single(store.Current.Devices[k1].Functions);
    }

    [AvaloniaFact]
    public void AContact_GivenTheTagOfACoilWithNoPart_BecomesThatRelaysContact_InPlaceOrInProperties()
    {
        // ADR 0023 (EPLAN): same tag, same device - typing K1 on K2's contact joins it to K1 at once, with its function.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(editor, 50, 100);
        editor.Cancel();
        var k1 = Assert.Single(store.Current.Devices.Values).Id;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-no"));
        editor.PlacementOptions!.Symbol!.SelectedDevice = editor.PlacementOptions.Symbol.DeviceChoices.Single(c => c.IsNew); // not K1's yet
        Click(editor, 150, 100);
        editor.PlacementOptions!.Symbol!.SelectedDevice = editor.PlacementOptions.Symbol.DeviceChoices.Single(c => c.IsNew);
        Click(editor, 250, 100);
        editor.Cancel();
        var contacts = store.Current.Sheets[editor.SheetId].Symbols.Values.Where(s => s.DeviceId != k1).ToList();
        Assert.Equal(2, contacts.Count);

        editor.State.ReplaceSelection([EntityRef.Of(contacts[0].Id)]);
        vm.CommandLine.Invoke("EDITTEXT");
        editor.InPlaceEdit!.Fields[0].Text = "K1";
        Assert.True(editor.InPlaceEdit.Apply());

        Assert.Equal(k1, store.Current.Sheets[editor.SheetId].Symbols[contacts[0].Id].DeviceId);
        Assert.Equal(2, store.Current.Devices[k1].Functions.Count);
        Assert.False(store.Current.Devices.ContainsKey(contacts[0].DeviceId));

        editor.State.ReplaceSelection([EntityRef.Of(contacts[1].Id)]);
        var tag = vm.Properties.Sections.SelectMany(s => s.Fields).First(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnTag);
        tag.Value = "K1";

        Assert.Equal(k1, store.Current.Sheets[editor.SheetId].Symbols[contacts[1].Id].DeviceId);
        Assert.Equal(3, store.Current.Devices[k1].Functions.Count);
        Assert.Single(store.Current.Devices);
        Assert.True(store.Undo());
        Assert.Equal(2, store.Current.Devices.Count);
    }

    private static (MainWindowViewModel Vm, SheetEditorViewModel Editor, Dcad.Core.Commands.DocumentStore Store, DeviceId A1) WithBcm()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        var a1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = a1, Tag = "A1", Parts = DeviceParts.Only(PartId.Parse("generic/bcm-48")) })).Succeeded);
        return (vm, editor, store, a1);
    }

    [AvaloniaFact]
    public void ALowSideOutput_PlacedOnTheEcu_IsOneOfItsLowSideFunctions()
    {
        // ADR 0023 (owner, 2026-12-06): drawing never makes a channel the part lacks - the choices are the ECU's free low-side functions.
        var (_, editor, store, a1) = WithBcm();
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/io-out-ls"));
        var options = editor.PlacementOptions!.Symbol!;
        Assert.Equal(["ls1", "ls2", "ls3", "ls4", "ls5", "ls6"], options.DeviceChoices.Where(c => c.Device == a1).Select(c => c.Role));
        options.SelectedDevice = options.DeviceChoices.First(c => c.Device == a1 && c.Role == "ls2");

        Click(editor, 100, 100);

        Assert.Equal("ls2", Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values, s => s.DeviceId == a1).Only);
    }

    [AvaloniaFact]
    public void AnOutputDrawnFirst_JoinsTheEcu_AsItsFirstFreeFunctionOfThatKind()
    {
        // Symbol first: a provisional device; joining A1 makes it A1's first free low-side function.
        var (vm, editor, store, a1) = WithBcm();
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/io-out-ls"));
        Click(editor, 100, 100);
        editor.Cancel();
        var loose = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        var provisional = loose.DeviceId;

        Assert.True(SchematicPages.For(vm.Host).Devices.JoinSymbol(editor.SheetId, loose.Id, a1));

        var joined = store.Current.Sheets[editor.SheetId].Symbols[loose.Id];
        Assert.Equal(a1, joined.DeviceId);
        Assert.Equal("ls1", joined.Only);
        Assert.False(store.Current.Devices.ContainsKey(provisional));
    }

    /// <summary>The device's value as shown (ADR 0023 §3: read through DeviceProperties).</summary>
    private static string ValueOf(Dcad.Core.Commands.DocumentStore store, DeviceId device) =>
        DeviceProperties.Display(store.Current, store.Context.Parts, store.Current.Devices[device]);

    [AvaloniaFact]
    public void TheTexts_OfAValuedDevice_ShowTheValue_AndHidingItOrShowingAnotherIsRemembered()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        var symbol = Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values);
        Assert.True(store.Execute(new UpdateDevice(store.Current.Devices[symbol.DeviceId] with { Description = "Main fuse" })).Succeeded);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(symbols: [symbol.Id]), origin: null);
        IReadOnlyList<PropertyFieldViewModel> Rows() =>
            vm.Properties.Sections.Single(s => s.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesTexts).Fields;
        PropertyFieldViewModel Row(string label) => Rows().Single(f => f.Label == label);

        Assert.Equal(Dcad.Sdk.Ui.PropertyField.True, Row(Dcad.Modules.Schematic.SchematicStrings.TextValue).Value);
        Assert.Equal(Dcad.Sdk.Ui.PropertyField.False, Row(Dcad.Modules.Schematic.SchematicStrings.TextDescription).Value);
        Assert.DoesNotContain(Rows(), f => f.Label == Dcad.Modules.Schematic.SchematicStrings.TextPart); // no part, no part number
        Assert.NotNull(Row(Dcad.Modules.Schematic.SchematicStrings.TextPinNumbers));

        Row(Dcad.Modules.Schematic.SchematicStrings.TextValue).Value = Dcad.Sdk.Ui.PropertyField.False;
        Row(Dcad.Modules.Schematic.SchematicStrings.TextDescription).Value = Dcad.Sdk.Ui.PropertyField.True;

        var after = store.Current.Sheets[editor.SheetId].Symbols[symbol.Id].Texts;
        Assert.False(after[TextField.Value].Shown);
        Assert.True(after[TextField.Description].Shown);
        Assert.Contains(editor.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>(), t => t.Field == TextField.Description);

        Row(Dcad.Modules.Schematic.SchematicStrings.TextValue).Value = Dcad.Sdk.Ui.PropertyField.True; // back to its default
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
        Assert.Equal("15 A", ValueOf(store, symbol.DeviceId));
        Assert.Empty(store.Current.Devices[symbol.DeviceId].Parts); // the value is the device's own (ADR 0023 §3), no part is made
    }

    [AvaloniaFact]
    public void AGroundSymbol_TakesItsOwnStyle_InProperties_OrFollowsTheProject()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        vm.CommandLine.Invoke("GND");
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
        Assert.Empty(lamp.Parts); // ADR 0023 §3: a symbol drawn first makes a device with no part, of the symbol's block
        Assert.Equal(FunctionTypeId.Parse("dcad/lamp"), Assert.Single(lamp.Functions.Values).Type);
    }

    [AvaloniaFact]
    public void ChangePart_GivesADeviceWithNoPart_ACommercialPart_AndItKeepsItsSymbolAndValue()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(editor, 50, 50);
        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Empty(device.Parts);
        Assert.True(PartResolver.TryResolve(store.Current, store.Context.Parts, PartId.Parse("generic/fuse-ato-10a"), out var target));
        Assert.True(Dcad.Modules.Schematic.Devices.PartAssignment.Fits(store.Current, store.Context.Parts, device, target));
        var match = Dcad.Engine.Devices.PartMatch.Suggest(store.Current, store.Context.Parts, device.Id, target);
        Assert.Empty(match.Unmatched);

        Assert.True(store.Execute(new ChangeDevicePart(device.Id, target.Id, match.PinMap) { RoleMap = match.RoleMap }).Succeeded);

        Assert.Equal(target.Id, DeviceParts.MainId(store.Current.Devices[device.Id]));
        Assert.NotNull(Assert.Single(store.Current.Sheets[editor.SheetId].Symbols.Values).Function); // still drawn as the fuse
        Assert.Equal("20 A", ValueOf(store, device.Id)); // what the project gave the function follows it (ADR 0023 §8)
        Assert.True(store.Undo());
        Assert.Empty(store.Current.Devices[device.Id].Parts);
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

        var section = vm.Properties.Sections[0];
        var field = section.Fields.FirstOrDefault(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnValue);
        Assert.NotNull(field);
        Assert.Equal("15 A", field.Value);

        field.Value = "25";

        Assert.Equal("25 A", ValueOf(store, f1.Id));
        Assert.Equal("15 A", ValueOf(store, store.Current.Devices.Values.Single(d => d.Tag == "F2").Id));
        Assert.Equal("25", Assert.Single(store.Current.Devices[f1.Id].Functions.Values).Values["rating"]);
        Assert.Empty(store.Current.LocalParts); // no part is made for a value

        Assert.True(store.Undo());
        Assert.Equal("15 A", ValueOf(store, f1.Id));

        field = vm.Properties.Sections[0].Fields.First(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnValue);
        field.Value = string.Empty;
        Assert.Equal(string.Empty, ValueOf(store, f1.Id));
    }

    [AvaloniaFact]
    public void PropertiesViewModel_ShowsEveryTechnicalField_OfEachFunction_AndEditsItOnTheFunction()
    {
        // P8 (ADR 0023 §8): a device's technical data are its blocks' fields, by function - its own value, else its part's.
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "15");
        Click(editor, 50, 50);
        var f1 = Assert.Single(store.Current.Devices.Values);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [f1.Id]), origin: null);

        var section = vm.Properties.Sections.Single(s => s.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesTechnical);
        var rating = section.Fields.Single(f => (f.Value ?? string.Empty).Contains("15", StringComparison.Ordinal));

        rating.Value = "25";

        Assert.Equal("25", Assert.Single(store.Current.Devices[f1.Id].Functions.Values).Values["rating"]);
        Assert.True(store.Undo());
        Assert.Equal("15", Assert.Single(store.Current.Devices[f1.Id].Functions.Values).Values["rating"]);
    }

    [AvaloniaFact]
    public void PropertiesViewModel_HasNoValueField_ForABlockWithNoNumberField()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/diode")); // dcad/diode has no fields
        Click(editor, 50, 50);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [Assert.Single(store.Current.Devices.Values).Id]), origin: null);

        Assert.DoesNotContain(vm.Properties.Sections[0].Fields, f => f.Label == Dcad.Modules.Schematic.SchematicStrings.DeviceColumnValue);
    }
}
