// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;

namespace Dcad.App.Tests;

/// <summary>
/// SC-NAV-02, SC-NAV-04, U3.9: Design tab tests for grouping, filters, device tree and signals.
/// </summary>
public sealed class DesignTabViewModelTests
{
    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);
        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);
        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);
        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private static ProjectSessionViewModel NewSession(out DocumentStore store)
    {
        store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        return new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path)) { Store = store };
    }

    [Fact]
    public void DesignTab_GroupsDevices_ByCategory_Location_AndNone()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var k1 = DeviceId.New();
        var e1 = DeviceId.New();
        var f1 = DeviceId.New();

        store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id), Location = "=CABIN" }));
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Location = "=FRONT" }));
        store.Execute(new AddDevice(new Device { Id = f1, Tag = "F1", Parts = DeviceParts.Only(TestParts.Fuse.Id), Location = "=CABIN" }));

        var vm = new DesignTabViewModel(host);

        // Group by Category
        vm.Grouping = DesignGrouping.Category;
        Assert.NotEmpty(vm.Groups);
        var categoryTitles = vm.Groups.Select(g => g.Title).ToList();
        Assert.Equal(["lamp", "protection", "relays"], categoryTitles); // the test catalog has no groups: each group's last segment

        // Group by Location
        vm.Grouping = DesignGrouping.Location;
        var locationTitles = vm.Groups.Select(g => g.Title).ToList();
        Assert.Contains("=CABIN", locationTitles);
        Assert.Contains("=FRONT", locationTitles);
        var cabinGroup = vm.Groups.First(g => g.Title == "=CABIN");
        Assert.Equal(2, cabinGroup.Devices.Count);

        // Group by None
        vm.Grouping = DesignGrouping.None;
        Assert.Single(vm.Groups);
        Assert.Equal(3, vm.Groups[0].Devices.Count);
    }

    [Fact]
    public void DesignTab_FiltersDevices_NotPlaced_AndOpenPins()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var sheetId = SheetId.New();
        store.Execute(new AddSheet(new Sheet { Id = sheetId, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }));

        var k1 = DeviceId.New();
        var e1 = DeviceId.New();

        // K1 is placed, but has open pins
        store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }));
        store.Execute(new PlaceSymbol(sheetId, new SymbolInstance
        {
            Id = SymbolInstanceId.New(),
            DeviceId = k1,
            Position = new Point2(50, 50),
        }));

        // E1 is not placed at all
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));

        var vm = new DesignTabViewModel(host) { Grouping = DesignGrouping.None };

        // All filter
        vm.Filter = DesignFilter.All;
        Assert.Equal(2, vm.Groups[0].Devices.Count);

        // Not placed filter -> only E1
        vm.Filter = DesignFilter.NotPlaced;
        Assert.Single(vm.Groups[0].Devices);
        Assert.Equal("E1", vm.Groups[0].Devices[0].Tag);
        Assert.Equal(DeviceStatusKind.NotPlaced, vm.Groups[0].Devices[0].Status);
        Assert.Equal(DevicePlacement.None, vm.Groups[0].Devices[0].Placement);

        // Open pins filter -> only K1 (placed but unwired)
        vm.Filter = DesignFilter.OpenPins;
        Assert.Single(vm.Groups[0].Devices);
        Assert.Equal("K1", vm.Groups[0].Devices[0].Tag);
        Assert.Equal(DeviceStatusKind.OpenPins, vm.Groups[0].Devices[0].Status);
    }

    [Fact]
    public void DesignTab_SignalsSubTab_ListsDerivedNets_AndHighlightsNet()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var sheetId = SheetId.New();
        store.Execute(new AddSheet(new Sheet { Id = sheetId, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }));

        var k1 = DeviceId.New();
        var e1 = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }));
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));

        var wireId = WireId.New();
        store.Execute(new AddWire(new Wire
        {
            Id = wireId,
            Number = "101",
            SignalName = "PWR_12V",
            CsaMm2 = 1.0,
            Color = "RD",
            A = new PinRef(k1, "P", "30"),
            B = new PinRef(e1, "X1", "1"),
        }));

        var vm = new DesignTabViewModel(host);
        Assert.NotEmpty(vm.Signals);

        var pwrSignal = vm.Signals.FirstOrDefault(s => s.SignalName == "PWR_12V");
        Assert.NotNull(pwrSignal);
        Assert.Equal(1, pwrSignal.WireCount);
        Assert.Equal(2, pwrSignal.PinCount);

        // Highlight signal selects wires of the net
        vm.HighlightSignal(pwrSignal);
        Assert.Contains(wireId, host.Selection.Wires);
    }

    [Fact]
    public void DesignTab_DuplicateDevice_CreatesNewDeviceWithSamePart()
    {
        var session = NewSession(out var store);
        var host = ShellTestExtensions.Host(session);

        var k1 = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id), Location = "=CABIN" }));

        var vm = new DesignTabViewModel(host) { Grouping = DesignGrouping.None };
        var deviceNode = vm.Groups[0].Devices.First(d => d.Id == k1);

        vm.DuplicateDevice(deviceNode);

        // Should now have K1 and K2
        Assert.Equal(2, store.Current.Devices.Count);
        var k2 = store.Current.Devices.Values.First(d => d.Tag == "K2");
        Assert.Equal(TestParts.Relay.Id, DeviceParts.MainId(k2));
        Assert.Equal("=CABIN", k2.Location);
    }

    [Fact]
    public void TheSegments_ChooseAFilterOrTheSignals_AndTheFunnelCountsWhatNarrows()
    {
        var vm = new DesignTabViewModel(ShellTestExtensions.Host(NewSession(out _)));
        Assert.Equal(DesignFilter.All, vm.SelectedView!.Filter);
        Assert.False(vm.IsFiltered);

        vm.SelectedView = vm.Views.Single(v => v.Filter is null);
        Assert.True(vm.ShowsSignals);

        vm.SelectedView = vm.Views.Single(v => v.Filter == DesignFilter.OpenPins); // a filter leaves the signals
        Assert.False(vm.ShowsSignals);
        Assert.Equal(DesignFilter.OpenPins, vm.Filter);

        vm.SearchText = "K";
        Assert.Equal(2, vm.FilterCount);
        vm.SelectedView = null; // a list box with no row chosen changes nothing
        Assert.Equal(DesignFilter.OpenPins, vm.Filter);
    }

    [Fact]
    public void AFoldedGroup_StaysFoldedThroughAnEdit_AndASearchShowsWhatItFinds()
    {
        var host = ShellTestExtensions.Host(NewSession(out var store));
        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id), Location = "=CABIN" }));
        var vm = new DesignTabViewModel(host) { Grouping = DesignGrouping.Location };
        vm.Groups.Single().IsExpanded = false;

        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Location = "=FRONT" }));
        Assert.False(vm.Groups.Single(g => g.Title == "=CABIN").IsExpanded);
        Assert.True(vm.Groups.Single(g => g.Title == "=FRONT").IsExpanded);

        vm.SearchText = "K1";
        Assert.True(vm.Groups.Single().IsExpanded);
        vm.SearchText = string.Empty;
        Assert.False(vm.Groups.Single(g => g.Title == "=CABIN").IsExpanded);
    }
}
