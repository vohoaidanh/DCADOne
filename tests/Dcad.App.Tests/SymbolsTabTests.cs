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

namespace Dcad.App.Tests;

/// <summary>CR-07, Step S2: Symbol-First drafting flow and parameterized generic parts.</summary>
public sealed class SymbolsTabTests
{
    private static SymbolsTabViewModel Tab(MainWindowViewModel vm) => new(vm.Host);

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
    public void TheTab_ListsAllLibrarySymbols_WithPreviews()
    {
        var tab = Tab(NewViewModel());

        Assert.True(tab.Symbols.Count >= 38, "45 bundled symbols minus the 7 that are not in the palette");
        Assert.DoesNotContain(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/ground-chassis"));
        Assert.DoesNotContain(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/terminal"));
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/alternator"));
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/starter-motor"));
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/emergency-stop"));
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/mosfet-n"));
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/sensor-temperature"));
        Assert.All(tab.Symbols, s => Assert.NotNull(s.Preview));
    }

    [AvaloniaFact]
    public void Search_And_CategoryFilter_NarrowSymbols()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "emergency";
        Assert.Equal(SymbolRef.Parse("dcad.iec/emergency-stop"), Assert.Single(tab.Symbols).Id);

        tab.SearchText = string.Empty;
        var fuseCategory = tab.Categories.FirstOrDefault(c => c.Value == PartCategory.Fuse);
        Assert.NotNull(fuseCategory);
        tab.SelectedCategory = fuseCategory;
        Assert.All(tab.Symbols, s => Assert.Equal(PartCategory.Fuse, s.Category));
    }

    [AvaloniaFact]
    public void Search_FindsBySymbolNameInBothLanguages_AndByKeyword()
    {
        var tab = Tab(NewViewModel());

        tab.SearchText = "cầu chì";
        Assert.Contains(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.All(tab.Symbols, s => Assert.Equal(PartCategory.Fuse, s.Category));

        tab.SearchText = "bulb";
        Assert.Equal(SymbolRef.Parse("dcad.iec/lamp"), Assert.Single(tab.Symbols).Id);

        tab.SearchText = "Fusible LINK";
        Assert.Equal(SymbolRef.Parse("dcad.iec/fusible-link"), Assert.Single(tab.Symbols).Id);

        tab.SearchText = "zzz";
        Assert.Empty(tab.Symbols);
    }

    [AvaloniaFact]
    public void TheCategory_ComesFromTheSymbol_NotFromItsId()
    {
        var tab = Tab(NewViewModel());

        // "dcad.iec/resistor" has no 'fuse' in its id and is generic; "alternator" is generic, not guessed from the id.
        Assert.Equal(PartCategory.Generic, tab.Symbols.Single(s => s.Id == SymbolRef.Parse("dcad.iec/alternator")).Category);
        Assert.Equal(PartCategory.Relay, tab.Symbols.Single(s => s.Id == SymbolRef.Parse("dcad.iec/relay-coil")).Category);
    }

    [AvaloniaFact]
    public void TheRows_AreNamedInTheUiLanguage_AndSortedByThatName()
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("vi");
            var tab = Tab(NewViewModel());

            Assert.Equal("Cầu chì", tab.Symbols.Single(s => s.Id == SymbolRef.Parse("dcad.iec/fuse")).Name);
            var names = tab.Symbols.Select(s => s.Name).ToList();
            Assert.Equal(names.Order(StringComparer.Create(new System.Globalization.CultureInfo("vi"), ignoreCase: false)), names);

            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en");
            Assert.Equal("Fuse", Tab(NewViewModel()).Symbols.Single(s => s.Id == SymbolRef.Parse("dcad.iec/fuse")).Name);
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

        Assert.Single(tab.Symbols, s => s.Id == SymbolRef.Parse("dcad.iec/fuse"));
        Assert.Equal("Project fuse", tab.Symbols.Single(s => s.Id == SymbolRef.Parse("dcad.iec/fuse")).Symbol.Description);
        Assert.DoesNotContain(tab.Symbols, s => s.Id == SymbolRef.Parse("my.ns/hidden"));
    }

    [AvaloniaFact]
    public void PlacingSymbol_WithoutRating_CreatesGenericPartAndPlacesDevice()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse")));
        editor.PointerMove(new Point2(50, 50));
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var placed = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("F1", placed.Tag);
        Assert.Equal(PartId.Parse("generic/fuse"), placed.PartId);
        Assert.True(store.Current.LocalParts.ContainsKey(placed.PartId));

        var sheet = store.Current.Sheets[editor.SheetId];
        var symbol = Assert.Single(sheet.Symbols.Values);
        Assert.Equal(placed.Id, symbol.DeviceId);
    }

    [AvaloniaFact]
    public void PlacingSymbol_WithRating_CreatesParameterizedGenericPart()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20A"));
        editor.PointerMove(new Point2(50, 50));
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var placed = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("F1", placed.Tag);
        Assert.Equal(PartId.Parse("generic/fuse-20a"), placed.PartId);
        Assert.True(store.Current.LocalParts.TryGetValue(placed.PartId, out var part));
        Assert.Equal("20A", part.Attributes["rating"]);
        Assert.Equal("20", part.Attributes["ratingA"]);
        Assert.Equal("Fuse, blade (20A)", part.Description);

        // Next click with different rating
        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/resistor"), "4.7k"));
        editor.PointerMove(new Point2(100, 100));
        editor.PointerDown(new Point2(100, 100));
        editor.PointerUp(new Point2(100, 100));

        var resistor = store.Current.Devices.Values.Single(d => d.Tag == "A1");
        Assert.Equal(PartId.Parse("generic/resistor-4.7k"), resistor.PartId);
        Assert.True(store.Current.LocalParts.TryGetValue(resistor.PartId, out var rPart));
        Assert.Equal("4.7k", rPart.Attributes["resistance"]);
    }

    [AvaloniaFact]
    public void DragAndDrop_Symbol_PlacesOnSheet()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        var symbolRef = SymbolRef.Parse("dcad.iec/lamp");
        editor.Drop(null, null, symbolRef, new Point2(75, 75));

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

        // 1. Place a generic fuse 20A
        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20A");
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("F1", device.Tag);
        Assert.Equal(PartId.Parse("generic/fuse-20a"), device.PartId);

        // 2. Change part to a commercial/bundled part generic/fuse-ato-10a
        var targetPart = PartId.Parse("generic/fuse-ato-10a");
        var pinMap = Dcad.Core.Collections.ValueDictionary.Create([
            new KeyValuePair<LocalPinRef, LocalPinRef>(new LocalPinRef("P", "1"), new LocalPinRef("P", "1")),
            new KeyValuePair<LocalPinRef, LocalPinRef>(new LocalPinRef("P", "2"), new LocalPinRef("P", "2")),
        ]);

        var result = store.Execute(new ChangeDevicePart(device.Id, targetPart, pinMap));
        Assert.True(result.Succeeded);

        var updatedDevice = store.Current.Devices[device.Id];
        Assert.Equal(targetPart, updatedDevice.PartId);

        // 3. Undo restores generic part
        Assert.True(store.Undo());
        Assert.Equal(PartId.Parse("generic/fuse-20a"), store.Current.Devices[device.Id].PartId);
    }

    [AvaloniaFact]
    public void PropertiesViewModel_DisplaysAndUpdatesRating()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        var store = vm.Session.Store!;

        editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "15A");
        editor.PointerDown(new Point2(50, 50));
        editor.PointerUp(new Point2(50, 50));

        var device = Assert.Single(store.Current.Devices.Values);
        vm.Selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [device.Id]), origin: null);

        var props = vm.Properties;
        Assert.True(props.CanChangePart);

        var devSection = Assert.Single(props.Sections);
        var ratingField = devSection.Fields.FirstOrDefault(f => f.Label == Localization.Strings.DeviceColumnRating);
        Assert.NotNull(ratingField);
        Assert.Equal("15A", ratingField.Value);

        // Update rating to 25A
        ratingField.Value = "25A";

        var updated = store.Current.Devices[device.Id];
        Assert.Equal(PartId.Parse("generic/fuse-25a"), updated.PartId);
        Assert.True(store.Current.LocalParts.TryGetValue(updated.PartId, out var part25));
        Assert.Equal("25", part25.Attributes["ratingA"]);
    }
}
