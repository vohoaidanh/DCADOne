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
/// DL-01, DL-03, SR-CHECK-02..06 (U3.10): Device and wire property dialogs and verification checks.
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
        public void NewDevice(PartId? part) { }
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

    [Fact]
    public void DevicePropertiesViewModel_Populates_AndAppliesChanges()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var devId = DeviceId.New();
        store.Execute(new AddDevice(new Device
        {
            Id = devId,
            Tag = "K1",
            PartId = TestParts.Relay.Id,
            Description = "Main Relay",
            Location = "=CABIN"
        }));

        var vm = new DevicePropertiesViewModel(store, devId, host);
        Assert.Equal("K1", vm.Tag);
        Assert.Equal("Main Relay", vm.Description);
        Assert.Equal("=CABIN", vm.Location);
        Assert.Equal(TestParts.Relay.Id.ToString(), vm.PartId);
        Assert.NotEmpty(vm.Connections);

        // Edit properties
        vm.Tag = "K2";
        vm.Description = "Fuel Pump Relay";
        vm.Location = "=ENGINE";

        bool applied = false;
        vm.Applied += (_, _) => applied = true;
        vm.Apply();

        Assert.True(applied);
        var updated = store.Current.Devices[devId];
        Assert.Equal("K2", updated.Tag);
        Assert.Equal("Fuel Pump Relay", updated.Description);
        Assert.Equal("=ENGINE", updated.Location);
    }

    [Fact]
    public void DevicePropertiesViewModel_Validation_FailsOnEmptyTag()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var devId = DeviceId.New();
        store.Execute(new AddDevice(new Device
        {
            Id = devId,
            Tag = "K1",
            PartId = TestParts.Relay.Id
        }));

        var vm = new DevicePropertiesViewModel(store, devId, host);
        vm.Tag = "   ";

        bool applied = false;
        vm.Applied += (_, _) => applied = true;
        vm.Apply();

        Assert.False(applied);
        Assert.NotNull(vm.ErrorMessage);
        Assert.Equal("K1", store.Current.Devices[devId].Tag);
    }

    [Fact]
    public void WirePropertiesViewModel_Populates_AndAppliesChanges()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var devA = DeviceId.New();
        var devB = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = devA, Tag = "G1", PartId = TestParts.Lamp.Id }));
        store.Execute(new AddDevice(new Device { Id = devB, Tag = "F1", PartId = TestParts.Fuse.Id }));

        var wireId = WireId.New();
        store.Execute(new AddWire(new Wire
        {
            Id = wireId,
            Number = "101",
            CsaMm2 = 1.5,
            Color = "RD",
            SignalName = "+12V",
            A = new PinRef(devA, "X1", "1"),
            B = new PinRef(devB, "X1", "1")
        }));

        var vm = new WirePropertiesViewModel(store, wireId, host);
        Assert.Equal("101", vm.Number);
        Assert.Equal("RD", vm.Color);
        Assert.Equal("+12V", vm.SignalName);
        Assert.Equal("1.5", vm.Csa);
        Assert.Contains("G1", vm.EndA);
        Assert.Contains("F1", vm.EndB);

        // Edit
        vm.Number = "102";
        vm.Color = "BK";
        vm.SignalName = "GND";
        vm.Csa = "2.5";

        bool applied = false;
        vm.Applied += (_, _) => applied = true;
        vm.Apply();

        Assert.True(applied);
        var updated = store.Current.Wires[wireId];
        Assert.Equal("102", updated.Number);
        Assert.Equal("BK", updated.Color);
        Assert.Equal("GND", updated.SignalName);
        Assert.Equal(2.5, updated.CsaMm2);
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

        pages.FilterOpenPins();
        Assert.Equal(DesignFilter.OpenPins, requestedFilter);

        pages.FilterUnplaced();
        Assert.Equal(DesignFilter.NotPlaced, requestedFilter);

        // DuplicateDevice
        var devId = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = devId, Tag = "K1", PartId = TestParts.Relay.Id }));
        host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(devId) });

        var duplicated = pages.DuplicateDevice();
        Assert.True(duplicated);
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.Contains(store.Current.Devices.Values, d => d.Tag == "K2");

        // Dangling off-sheet
        var sheet1 = SheetId.New();
        var sheet2 = SheetId.New();
        store.Execute(new AddSheet(new Sheet { Id = sheet1, Number = 1, Title = "P1", TemplateId = SheetTemplateDefaults.A3LandscapeId }));
        store.Execute(new AddSheet(new Sheet { Id = sheet2, Number = 2, Title = "P2", TemplateId = SheetTemplateDefaults.A3LandscapeId }));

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

        pages.FindDanglingOffSheet();
        Assert.Contains(cmd.History, msg => msg.Contains("DANGLING: found 1 dangling off-sheet end(s)."));
    }
}
