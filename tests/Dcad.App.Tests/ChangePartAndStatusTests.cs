// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.App.Selection;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Ribbon;

namespace Dcad.App.Tests;

/// <summary>CMD-CHGPART's dialog and SY-21's status.</summary>
public sealed class ChangePartAndStatusTests
{
    private static readonly Part Old = Make("x/old", "P", ("1", "IN"), ("2", "OUT"), ("3", string.Empty));
    private static readonly Part SameNames = Make("x/named", "Q", ("a", "OUT"), ("b", "IN"));
    private static readonly Part SameIds = Make("x/ids", "P", ("1", string.Empty), ("2", string.Empty), ("3", string.Empty));
    private static readonly Part Other = Make("x/other", "R", ("9", string.Empty));

    private static readonly DeviceId K1 = DeviceId.New();
    private static readonly DeviceId K2 = DeviceId.New();

    private static Part Make(string id, string port, params (string Id, string Name)[] pins) => new()
    {
        Id = PartId.Parse(id),
        Manufacturer = "X",
        Mpn = id[2..],
        Group = ProductGroupId.Generic,
        ConnectionPoints = [new PortDef { Id = port, Kind = PortKind.Blade, Pins = ValueList.From(pins.Select(p => new PinDef { Id = p.Id, Name = p.Name })) }],
    };

    private static Part TwoPorts(string id, params (string Port, string Pin)[] pins) => new()
    {
        Id = PartId.Parse(id),
        Manufacturer = "X",
        Mpn = id[2..],
        Group = ProductGroupId.Generic,
        ConnectionPoints = ValueList.From(pins.Select(p => new PortDef { Id = p.Port, Kind = PortKind.Blade, Pins = [new PinDef { Id = p.Pin }] })),
    };

    private static DocumentStore NewStore(bool wired, string wiredPin = "3")
    {
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(new InMemoryPartCatalog([Old, SameNames, SameIds, Other])));
        Assert.True(store.Execute(new AddDevice(new Device { Id = K1, Tag = "K1", Parts = DeviceParts.Only(Old.Id) })).Succeeded);
        Assert.True(store.Execute(new AddDevice(new Device { Id = K2, Tag = "K2", Parts = DeviceParts.Only(Other.Id) })).Succeeded);
        if (wired)
        {
            var wire = new Wire { Id = WireId.New(), Number = "7", A = new PinRef(K1, "P", wiredPin), B = new PinRef(K2, "R", "9"), CsaMm2 = 0.5, Color = "RD" };
            Assert.True(store.Execute(new AddWire(wire)).Succeeded);
        }

        return store;
    }

    // The dialog opens on compatible parts only (SF-07); these tests are about searching and mapping, so they see every part.
    private static ChangePartViewModel Dialog(DocumentStore store) => new(store, K1, [Old, SameNames, SameIds, Other]) { CompatibleOnly = false };

    [Fact]
    public void TheList_LeavesOutTheCurrentPart() =>
        Assert.DoesNotContain(Dialog(NewStore(false)).Parts, p => p.Id == Old.Id);

    [Fact]
    public void Pins_AutoMatchById()
    {
        var dialog = Dialog(NewStore(false));

        dialog.SelectedPart = SameIds;

        Assert.Equal(["P.1", "P.2", "P.3"], dialog.Rows.Select(r => r.SelectedNew));
    }

    [Fact]
    public void Pins_AutoMatchByName_ThenGo()
    {
        var dialog = Dialog(NewStore(false));

        dialog.SelectedPart = SameNames;

        Assert.Equal(["Q.b", "Q.a", ChangePartViewModel.NoPin], dialog.Rows.Select(r => r.SelectedNew));
    }

    [Fact]
    public void WiresOnPinsThatGo_AreListed_AndMustBeConfirmed()
    {
        var store = NewStore(true);
        var dialog = Dialog(store);

        dialog.SelectedPart = SameNames;

        Assert.True(dialog.HasDroppedWires);
        Assert.Equal("7", dialog.DroppedWires);
        Assert.False(dialog.ApplyCommand.CanExecute(null));

        dialog.ConfirmDrop = true;
        Assert.True(dialog.ApplyCommand.CanExecute(null));
        var applied = false;
        dialog.Applied += (_, _) => applied = true;
        dialog.ApplyCommand.Execute(null);

        Assert.True(applied);
        Assert.Empty(store.Current.Wires);
        Assert.Equal(SameNames.Id, DeviceParts.MainId(store.Current.Devices[K1]));
    }

    [Fact]
    public void ChangingARow_UpdatesTheList()
    {
        var dialog = Dialog(NewStore(true, wiredPin: "1"));
        dialog.SelectedPart = SameNames;
        Assert.False(dialog.HasDroppedWires);

        dialog.Rows[0].SelectedNew = ChangePartViewModel.NoPin;

        Assert.True(dialog.HasDroppedWires);
    }

    [Fact]
    public void ARejectedChange_ShowsWhy_AndStaysOpen()
    {
        var store = NewStore(false);
        var dialog = Dialog(store);
        dialog.SelectedPart = SameNames;
        dialog.Rows[0].SelectedNew = "Q.a";
        dialog.Rows[1].SelectedNew = "Q.a";
        var applied = false;
        dialog.Applied += (_, _) => applied = true;

        dialog.ApplyCommand.Execute(null);

        Assert.False(applied);
        Assert.NotNull(dialog.Error);
        Assert.Equal(Old.Id, DeviceParts.MainId(store.Current.Devices[K1]));
    }

    [Fact]
    public void Search_NarrowsTheList()
    {
        var dialog = Dialog(NewStore(false));

        dialog.Search = "named";

        Assert.Equal(SameNames.Id, Assert.Single(dialog.Parts).Id);
    }

    [Fact]
    public void AWeakerMatch_DoesNotTakeThePinAnotherOldPinMatchesExactly()
    {
        var old = TwoPorts("x/two", ("A", "1"), ("B", "1"));
        var target = TwoPorts("x/one", ("B", "1"));
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(new InMemoryPartCatalog([old, target])));
        Assert.True(store.Execute(new AddDevice(new Device { Id = K1, Tag = "K1", Parts = DeviceParts.Only(old.Id) })).Succeeded);
        var dialog = new ChangePartViewModel(store, K1, [target]);

        dialog.SelectedPart = target;

        Assert.Equal([ChangePartViewModel.NoPin, "B.1"], dialog.Rows.Select(r => r.SelectedNew));
    }

    [Fact]
    public void Searching_KeepsASelectedPartThatStillMatches_WithItsMap()
    {
        var dialog = Dialog(NewStore(false));
        dialog.SelectedPart = SameNames;
        dialog.Rows[0].SelectedNew = ChangePartViewModel.NoPin;
        var rows = dialog.Rows.ToList();

        dialog.Search = "named";

        Assert.Equal(SameNames.Id, dialog.SelectedPart?.Id);
        Assert.Equal(rows, dialog.Rows);
        Assert.Equal(ChangePartViewModel.NoPin, dialog.Rows[0].SelectedNew);

        dialog.Search = "other";

        Assert.Null(dialog.SelectedPart);
        Assert.Equal(Other.Id, Assert.Single(dialog.Parts).Id);

        dialog.Search = string.Empty;

        Assert.Equal([SameNames.Id, SameIds.Id, Other.Id], dialog.Parts.Select(p => p.Id));
    }

    [Fact]
    public void Search_LooksAtTheMpnItShows_AndTheManufacturer()
    {
        var part = Other with { Mpn = "ZZ9", Manufacturer = "Acme" };
        var dialog = new ChangePartViewModel(NewStore(false), K1, [SameIds, part]) { CompatibleOnly = false };

        dialog.Search = "zz9";
        Assert.Equal(part.Id, Assert.Single(dialog.Parts).Id);

        dialog.Search = "acme";
        Assert.Equal(part.Id, Assert.Single(dialog.Parts).Id);
    }

    [Fact]
    public void AConfirmation_CoversOnlyTheWiresItWasGivenFor()
    {
        var store = NewStore(true);
        var dialog = Dialog(store);
        dialog.SelectedPart = SameNames;
        dialog.ConfirmDrop = true;

        var second = new Wire { Id = WireId.New(), Number = "8", A = new PinRef(K1, "P", "1"), B = new PinRef(K2, "R", "9"), CsaMm2 = 0.5, Color = "RD" };
        Assert.True(store.Execute(new AddWire(second)).Succeeded);
        dialog.Rows[0].SelectedNew = ChangePartViewModel.NoPin;

        Assert.Contains("8", dialog.DroppedWires, StringComparison.Ordinal);
        Assert.False(dialog.ConfirmDrop);
        Assert.False(dialog.ApplyCommand.CanExecute(null));
    }

    [Fact]
    public void AComboThatClearsItself_MeansThePinGoes_NotACrash()
    {
        var dialog = Dialog(NewStore(true, wiredPin: "1"));
        dialog.SelectedPart = SameNames;

        dialog.Rows[0].SelectedNew = null;

        Assert.True(dialog.HasDroppedWires);
    }

    [Fact]
    public void FixingTheMap_ClearsTheRejection()
    {
        var dialog = Dialog(NewStore(false));
        dialog.SelectedPart = SameNames;
        dialog.Rows[0].SelectedNew = "Q.a";
        dialog.ApplyCommand.Execute(null);
        Assert.NotNull(dialog.Error);

        dialog.Rows[1].SelectedNew = "Q.b";

        Assert.Null(dialog.Error);
    }

    [Fact]
    public void Status_NamesThePort_WhenThePartHasSeveral()
    {
        var part = TwoPorts("x/two", ("A", "1"), ("B", "1"));
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(new InMemoryPartCatalog([part])));
        Assert.True(store.Execute(new AddDevice(new Device { Id = K1, Tag = "K1", Parts = DeviceParts.Only(part.Id) })).Succeeded);
        PlaceOnANewSheet(store, K1);

        Assert.Contains("A.1, B.1", DeviceStatus.Of(store.Current, store.Context.Parts)[K1].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Status_OfADeviceWhosePartIsUnknown_IsNotComplete()
    {
        var store = NewStore(false);
        PlaceOnANewSheet(store, K1);
        var document = store.Current with { LocalParts = ValueDictionary<PartId, Part>.Empty };

        var status = DeviceStatus.Of(document, new InMemoryPartCatalog([]))[K1];

        Assert.Equal("⚠", status.Glyph);
        Assert.False(string.IsNullOrEmpty(status.Detail));
    }

    [Fact]
    public void Status_MayChange_WithAPartChange_ButNotWithAMove()
    {
        var store = NewStore(false);
        var sheet = PlaceOnANewSheet(store, K1);
        var symbol = store.Current.Sheets[sheet].Symbols.Keys.Single();
        bool? mayChange = null;
        store.DocumentChanged += (_, e) => mayChange = DeviceStatus.MayChange(e);

        Assert.True(store.Execute(new MoveSymbols(sheet, [symbol], new Point2(10, 0))).Succeeded);
        Assert.False(mayChange);

        Assert.True(store.Execute(new UpdateDevice(store.Current.Devices[K1] with { Parts = DeviceParts.Only(SameIds.Id) })).Succeeded);
        Assert.True(mayChange);
    }

    [Fact]
    public void Status_OnAFullyConnectedDevice_HasNoDetail_SoNoEmptyTooltip()
    {
        var store = NewStore(true, wiredPin: "3");
        PlaceOnANewSheet(store, K2);

        Assert.Null(DeviceStatus.Of(store.Current, store.Context.Parts)[K2].Detail);
    }

    private sealed class NoDialogs : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private static readonly (Part Part, LibrarySymbol[] Symbols) CoilDrawn = TestDrawings.WithRoles(Make("x/coil", "P", ("1", string.Empty)), "coil");
    private static readonly (Part Part, LibrarySymbol[] Symbols) ContactDrawn = TestDrawings.WithRoles(Make("x/contact", "P", ("1", string.Empty)), "contact", "changeover");
    private static readonly Part Coil = CoilDrawn.Part;
    private static readonly Part Contact = ContactDrawn.Part;

    private static (DocumentStore Store, ProjectSessionViewModel Session, SelectionModel Selection, SheetId Sheet, SymbolInstanceId Symbol) SelectedSymbol()
    {
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(new InMemoryPartCatalog([Coil, Contact], [.. CoilDrawn.Symbols, .. ContactDrawn.Symbols])));
        Assert.True(store.Execute(new AddDevice(new Device { Id = K1, Tag = "K1", Parts = DeviceParts.Only(Coil.Id) })).Succeeded);
        var sheet = PlaceOnANewSheet(store, K1);
        var symbol = store.Current.Sheets[sheet].Symbols.Keys.Single();
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json"));
        var session = new ProjectSessionViewModel(new NoDialogs(), settings) { Store = store };
        var selection = new SelectionModel();
        selection.Attach(store);
        selection.Select(SelectionSet.Of(devices: [K1], symbols: [symbol]), origin: null);
        return (store, session, selection, sheet, symbol);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact] // the preview is a control
    public void ThePreview_FollowsAPartChangeOfASelectedDevice_AndAVariantChange()
    {
        var (store, session, selection, sheet, symbol) = SelectedSymbol();
        var properties = ShellTestExtensions.Properties(session, selection, ShellTestExtensions.Host(session, selection));

        // A device selected alone (no symbol): its part change rebuilds the sections (Value field, preview).
        selection.Select(SelectionSet.Of(devices: [K1]), origin: null);
        var first = properties.Preview;
        Assert.NotNull(first);
        Assert.True(store.Execute(new UpdateDevice(store.Current.Devices[K1] with { Parts = DeviceParts.Only(Contact.Id) })).Succeeded);
        Assert.NotSame(first, properties.Preview);

        // CR-55: a symbol picked on the page is seen there; no picture of it beside the page. Drawn as another role, its sections are built again.
        selection.Select(SelectionSet.Of(devices: [K1], symbols: [symbol]), origin: null);
        Assert.Null(properties.Preview);
        var second = properties.Sections[0];
        Assert.True(store.Execute(new Dcad.Core.Commands.Sheets.SetSymbolVariant(sheet, symbol, "changeover")).Succeeded);
        Assert.NotSame(second, properties.Sections[0]);
    }

    [Fact]
    public void TheVariantField_OffersTheRolesOfTheNewPart_AfterAPartChange()
    {
        var (store, session, selection, _, _) = SelectedSymbol();
        var properties = ShellTestExtensions.Properties(session, selection, ShellTestExtensions.Host(session, selection));
        PropertyFieldViewModel Variant() => properties.Sections.SelectMany(s => s.Fields).Single(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolVariant);
        Assert.Contains("coil", Variant().Options!);

        Assert.True(store.Execute(new UpdateDevice(store.Current.Devices[K1] with { Parts = DeviceParts.Only(Contact.Id) })).Succeeded);

        Assert.Equal(["contact", "changeover", Dcad.Modules.Schematic.SchematicStrings.PropertiesVariantGenerated], Variant().Options);
    }

    [Fact]
    public void TheVariantCombo_FollowsTheDocument()
    {
        var (store, session, selection, sheet, symbol) = SelectedSymbol();
        var combo = new SchematicRibbon().Choices("SR-SYM-05", ShellTestExtensions.Host(session, selection))!;
        var changes = 0;
        combo.Changed += (_, _) => changes++;
        Assert.Equal(string.Empty, combo.Current);

        Assert.True(store.Execute(new SetSymbolVariant(sheet, symbol, "coil")).Succeeded);

        Assert.Equal("coil", combo.Current);
        Assert.True(changes > 0);

        changes = 0;
        Assert.True(store.Undo());

        Assert.Equal(string.Empty, combo.Current);
        Assert.True(changes > 0);
    }

    private static SheetId PlaceOnANewSheet(DocumentStore store, DeviceId device)
    {
        var sheet = new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId };
        Assert.True(store.Execute(new AddSheet(sheet)).Succeeded);
        Assert.True(store.Execute(new PlaceSymbol(sheet.Id, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device, Position = new Point2(0, 0) })).Succeeded);
        return sheet.Id;
    }

    [Fact]
    public void Status_TellsNotPlaced_OpenPins_AndComplete()
    {
        var store = NewStore(true, wiredPin: "1");
        Assert.Equal("○", DeviceStatus.Of(store.Current, store.Context.Parts)[K1].Glyph);

        var sheet = new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId };
        Assert.True(store.Execute(new AddSheet(sheet)).Succeeded);
        foreach (var device in new[] { K1, K2 })
        {
            Assert.True(store.Execute(new PlaceSymbol(sheet.Id, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device, Position = new Point2(0, 0) })).Succeeded);
        }

        var statuses = DeviceStatus.Of(store.Current, store.Context.Parts);
        Assert.Equal("⚠", statuses[K1].Glyph);
        Assert.Contains("2, 3", statuses[K1].Detail, StringComparison.Ordinal);
        Assert.Equal("✓", statuses[K2].Glyph);
    }
}
