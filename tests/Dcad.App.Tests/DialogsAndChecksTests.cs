// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Dcad.App.Plugins;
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
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>
/// DL-01, DL-03, SR-CHECK-02..06 (U3.10): the Properties dialog of a device and a wire (D-109) and verification checks.
/// </summary>
public sealed class DialogsAndChecksTests
{
    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);
        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);
        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);
        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private sealed class NoShell : IShellViews
    {
        public void OpenView(string viewId, string? key) { }
        public void ShowToolOptions(Func<object>? content) { }
        public void ShowNavigationTab(string tabId) { }
        public void CloseView(string viewId, string? key) { }
        public bool RevealSelection() => false;
        public Task ShowDialogAsync(object dialog) => Task.CompletedTask;
        public void ShowCursorStatus(string? text) { }
        public void ShowSnapStatus(string? text) { }
        public void ShowGridStatus(double stepMm) { }
        public void ShowZoomStatus(string? text) { }
    }

    private static ProjectSessionViewModel NewSession(out DocumentStore store)
    {
        store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        return new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path)) { Store = store };
    }

    private static PropertiesDialogViewModel Dialog(DocumentStore store, IUiHost host, params EntityRef[] items) =>
        new(store, host, [new Dcad.Modules.Schematic.Properties.SchematicPropertySections()], items);

    private static PropertyFieldViewModel Field(PropertiesDialogViewModel dialog, string label) =>
        dialog.Pages.SelectMany(p => p.Fields).First(f => f.Label == label);

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void D109_TheDevicesDialog_ShowsTheColumnsFields_AndItsOwnPages_AndAppliesOnOkAsOneStep()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.AddLocation(new Location("ENG", "Engine bay"))).Succeeded);
        var devId = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = devId, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id), Description = "Main Relay" }));
        var dialog = Dialog(store, host, EntityRef.Of(devId));

        Assert.Contains(dialog.Pages, p => p.Title == Dcad.Modules.Schematic.SchematicStrings.UiConnections && !p.HasFields);
        Assert.Contains(dialog.Pages, p => p.Title == Dcad.Modules.Schematic.SchematicStrings.UiSymbols && !p.HasFields);
        var location = Field(dialog, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnLocation);
        Assert.Contains("ENG", location.Options!); // picked from the project's locations, not typed
        var links = Assert.IsType<Dcad.Modules.Schematic.Properties.DeviceLinksViewModel>(
            Assert.IsAssignableFrom<Avalonia.StyledElement>(dialog.Pages.First(p => p.Title == Dcad.Modules.Schematic.SchematicStrings.UiConnections).Content).DataContext);
        Assert.NotEmpty(links.Connections);

        var undoBefore = store.CanUndo;
        Field(dialog, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnTag).Value = "K2";
        Field(dialog, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnDescription).Value = "Fuel Pump Relay";
        location.Value = "ENG";
        Assert.Equal("K1", store.Current.Devices[devId].Tag); // nothing yet: edits wait for OK / Apply
        Assert.True(dialog.HasChanges);

        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.OkCommand.Execute(null);

        Assert.True(closed);
        var updated = store.Current.Devices[devId];
        Assert.Equal(("K2", "Fuel Pump Relay", "ENG"), (updated.Tag, updated.Description, updated.Location));
        Assert.True(store.Undo()); // one step undoes the three
        Assert.Equal(("K1", "Main Relay", (string?)null), (store.Current.Devices[devId].Tag, store.Current.Devices[devId].Description, store.Current.Devices[devId].Location));
        Assert.Equal(undoBefore, store.CanUndo);
    }

    [Fact]
    public void D109_ARefusedEdit_KeepsTheDialogOpen_WithTheReason()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);
        var (k1, k2) = (DeviceId.New(), DeviceId.New());
        store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }));
        store.Execute(new AddDevice(new Device { Id = k2, Tag = "K2", Parts = DeviceParts.Only(TestParts.Relay.Id) }));
        var dialog = Dialog(store, host, EntityRef.Of(k1));

        Field(dialog, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnTag).Value = "K2"; // taken
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.OkCommand.Execute(null);

        Assert.False(closed);
        Assert.NotNull(dialog.Error);
        Assert.Equal("K1", store.Current.Devices[k1].Tag);
        Assert.True(dialog.HasChanges); // the refused edit still waits, to be corrected
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void D109_TheWiresDialog_ReadsTheSizeAsTheProjectShowsIt_AndApplies()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);
        var devA = DeviceId.New();
        var devB = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = devA, Tag = "G1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        store.Execute(new AddDevice(new Device { Id = devB, Tag = "F1", Parts = DeviceParts.Only(TestParts.Fuse.Id) }));
        var wireId = WireId.New();
        store.Execute(new AddWire(new Wire { Id = wireId, Number = "101", CsaMm2 = 70, Color = "RD", SignalName = "+12V", A = new PinRef(devA, "X1", "1"), B = new PinRef(devB, "X1", "1") }));
        var dialog = Dialog(store, host, EntityRef.Of(wireId));

        Assert.Equal("Wire 101", dialog.Header.Replace(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, "Wire", StringComparison.Ordinal));
        var csa = Field(dialog, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireCsa);
        Assert.Equal(("70", "mm²"), (csa.Value, csa.UnitText)); // a size the list lacks is still shown and kept
        var ends = Assert.IsType<Dcad.Modules.Schematic.Properties.WireEndsViewModel>(
            Assert.IsAssignableFrom<Avalonia.StyledElement>(dialog.Pages.Single(p => p.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesWireEnds).Content).DataContext);
        Assert.Equal(("G1.X1.1", "F1.X1.1"), (ends.EndA, ends.EndB));

        Field(dialog, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireNumber).Value = "102";
        Field(dialog, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireSignal).Value = "GND";
        dialog.ApplyCommand.Execute(null);

        var updated = store.Current.Wires[wireId];
        Assert.Equal(("102", "GND", 70.0), (updated.Number, updated.SignalName, updated.CsaMm2));
        Assert.False(dialog.HasChanges);
    }

    [Fact]
    public void SchematicPages_Checks_FilterAndDanglingDetection()
    {
        var session = NewSession(out var store);
        var cmd = new CommandLineViewModel(session);
        var host = new UiHost(session, new SelectionModel(), cmd, new NoShell());
        var pages = SchematicPages.For(host);

        // FilterOpenPins & FilterUnplaced
        DesignFilter? requestedFilter = null;
        pages.DesignFilterRequested += f => requestedFilter = f;

        pages.Checks.FilterOpenPins();
        Assert.Equal(DesignFilter.OpenPins, requestedFilter);

        pages.Checks.FilterUnplaced();
        Assert.Equal(DesignFilter.NotPlaced, requestedFilter);

        // DuplicateDevice
        var devId = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = devId, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }));
        host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(devId) });

        var duplicated = pages.Devices.DuplicateDevice();
        Assert.True(duplicated);
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.Contains(store.Current.Devices.Values, d => d.Tag == "K2");

        // Dangling off-sheet
        var sheet1 = SheetId.New();
        var sheet2 = SheetId.New();
        store.Execute(new AddSheet(new Sheet { Id = sheet1, Number = 1, Title = "P1", PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        store.Execute(new AddSheet(new Sheet { Id = sheet2, Number = 2, Title = "P2", PlotFrameId = PlotFrameDefaults.A3LandscapeId }));

        var wireId = WireId.New();
        store.Execute(new AddWire(new Wire
        {
            Id = wireId,
            Number = "200",
            CsaMm2 = 1.0,
            Color = "WH",
            A = new PinRef(devId, "P", "30"),
            B = new PinRef(devId, "P", "85")
        }));

        var symId = SymbolInstanceId.New();
        var placeRes = store.Execute(new PlaceSymbol(sheet1, new SymbolInstance
        {
            Id = symId,
            DeviceId = devId,
            Position = new Point2(50, 50),
        }));
        Assert.True(placeRes.Succeeded, string.Join("; ", placeRes.Errors.Select(e => e.Message)));

        var offG1 = WireGraphicId.New();
        // Unmatched off-sheet anchor -> dangling
        var resGraphic = store.Execute(new AddWireGraphic(sheet1, new WireGraphic
        {
            Id = offG1,
            WireId = wireId,
            Start = new OffSheetAnchor(new Point2(100, 100), Direction.Right),
            End = new PinGraphicAnchor(symId, new LocalPinRef("P", "30"))
        }));
        Assert.True(resGraphic.Succeeded, string.Join("; ", resGraphic.Errors.Select(e => e.Message)));

        var xrefs = CrossReferenceCache.For(store.Current, store.Context.Parts);
        Assert.NotEmpty(xrefs.OffSheetReferences);
        Assert.Null(xrefs.OffSheetReferences[0].Target);
        Assert.Equal(sheet1, xrefs.OffSheetReferences[0].Sheet);
        Assert.Equal(offG1, xrefs.OffSheetReferences[0].Graphic);
        Assert.True(store.Current.Sheets.ContainsKey(sheet1));
        Assert.True(store.Current.Sheets[sheet1].WireGraphics.ContainsKey(offG1));

        pages.Checks.FindDanglingOffSheet();
        Assert.Contains(cmd.History, msg => msg.Contains("DANGLING: found 1 dangling off-sheet end(s)."));
    }
}
