// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;

namespace Dcad.App.Tests;

/// <summary>M5-T7 / U2.5: the Schematic module's Project tab lists sheets and devices and hands open / place requests
/// on.</summary>
public sealed class ProjectTabViewModelTests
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
    public void ListsSheetsByNumber_AndDevicesByTag_AndFollowsTheDocument()
    {
        var session = NewSession(out var store);
        var tree = new ProjectTabViewModel(ShellTestExtensions.Host(session), _ => { }, _ => { });
        Assert.Empty(tree.Sheets);

        store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 2, Title = "Lamps", TemplateId = SheetTemplateDefaults.A3LandscapeId }));
        store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }));
        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "K1", PartId = TestParts.Relay.Id }));
        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "E1", PartId = TestParts.Lamp.Id, Description = "Left" }));

        Assert.Equal(["1", "2  Lamps"], tree.Sheets.Select(s => s.Label));
        Assert.Equal(["E1  Left", "K1"], tree.Devices.Select(d => d.Label));
    }

    [Fact]
    public void ARenamedDevice_IsReSorted_AndAnEditOfNoShownFieldLeavesTheListAlone()
    {
        var session = NewSession(out var store);
        var k1 = DeviceId.New();
        store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", PartId = TestParts.Relay.Id }));
        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "E1", PartId = TestParts.Lamp.Id }));
        var tree = new ProjectTabViewModel(ShellTestExtensions.Host(session), _ => { }, _ => { });
        var changes = 0;
        tree.Devices.CollectionChanged += (_, _) => changes++;

        store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }));
        Assert.Equal(0, changes);

        store.Execute(new RenameDeviceTag(k1, "A1"));
        Assert.Equal(["A1", "E1"], tree.Devices.Select(d => d.Label));
    }

    [Fact]
    public void OpenSheetAndPlaceDevice_AreHandedToTheShell()
    {
        var session = NewSession(out var store);
        var sheetId = SheetId.New();
        var deviceId = DeviceId.New();
        store.Execute(new AddSheet(new Sheet { Id = sheetId, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }));
        store.Execute(new AddDevice(new Device { Id = deviceId, Tag = "E1", PartId = TestParts.Lamp.Id }));
        SheetId? opened = null;
        DeviceId? placed = null;
        var tree = new ProjectTabViewModel(ShellTestExtensions.Host(session), id => opened = id, id => placed = id);

        tree.OpenSheetCommand.Execute(tree.Sheets.Single());
        tree.PlaceDeviceCommand.Execute(tree.Devices.Single());

        Assert.Equal(sheetId, opened);
        Assert.Equal(deviceId, placed);
    }
}
