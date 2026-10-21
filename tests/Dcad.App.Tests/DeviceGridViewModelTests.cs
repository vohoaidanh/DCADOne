// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;

namespace Dcad.App.Tests;

/// <summary>M5-T5: the device manager grid. Every edit must go through a command (so undo works).</summary>
public sealed class DeviceGridViewModelTests
{
    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private static ProjectSessionViewModel NewSession() =>
        new(new FakeProjectDialogService(), new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));

    private static DocumentStore NewStoreWithDevices(params Device[] devices)
    {
        var context = new CommandContext(TestParts.Catalog);
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        foreach (var device in devices)
        {
            var result = new AddDevice(device).Apply(document, context);
            Assert.True(result.Succeeded, result.ToString());
            document = result.Document;
        }

        return new DocumentStore(document, context);
    }

    private static Device NewDevice(string tag, PartId partId, string? location = null, DeviceId? parentId = null) => new()
    {
        Id = DeviceId.New(),
        Tag = tag,
        PartId = partId,
        Location = location,
        ParentId = parentId,
    };

    [Fact]
    public void NoOpenProject_RowsAreEmpty()
    {
        var grid = new DeviceGridViewModel(NewSession());

        Assert.Empty(grid.Rows);
    }

    [Fact]
    public void OpeningAProject_PopulatesOneRowPerDevice_SortedByTag()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("K2", TestParts.Relay.Id), NewDevice("E1", TestParts.Lamp.Id));

        var grid = new DeviceGridViewModel(session);

        Assert.Equal(["E1", "K2"], grid.Rows.Select(r => r.Tag));
        Assert.Equal(TestParts.Lamp.Id.Value, grid.Rows[0].Part);
    }

    [Fact]
    public void EditingDescription_RunsAnUpdateDeviceCommand_AndUndoRevertsIt()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Description = "Left headlamp";

        Assert.Equal("Left headlamp", session.Store!.Current.Devices.Values.Single().Description);
        Assert.True(session.Store!.CanUndo);

        session.Store!.Undo();

        Assert.Equal(string.Empty, session.Store!.Current.Devices.Values.Single().Description);
    }

    [Fact]
    public void EditingTag_RetagsTheDevice()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Tag = "E2";

        Assert.Equal("E2", session.Store!.Current.Devices.Values.Single().Tag);
        Assert.Null(row.Error);
    }

    [Fact]
    public void EditingPart_WithAValidPartId_UpdatesIt()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Part = TestParts.Relay.Id.Value;

        Assert.Equal(TestParts.Relay.Id, session.Store!.Current.Devices.Values.Single().PartId);
        Assert.Null(row.Error);
    }

    [Fact]
    public void EditingPart_WithText_ThatIsNotAPartId_IsRejected_AndLeavesTheDeviceUnchanged()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Part = "not-a-part-id";

        Assert.Equal(TestParts.Lamp.Id, session.Store!.Current.Devices.Values.Single().PartId);
        Assert.NotNull(row.Error);
        Assert.False(session.Store!.CanUndo);
    }

    [Fact]
    public void EditingLocation_EmptyText_ClearsIt()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id, location: "FR"));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Location = "";

        Assert.Null(session.Store!.Current.Devices.Values.Single().Location);
    }

    [Fact]
    public void EditingParent_ByTag_ResolvesToTheMatchingDeviceId()
    {
        var session = NewSession();
        var relay = NewDevice("K2", TestParts.Relay.Id);
        session.Store = NewStoreWithDevices(relay, NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var lampRow = grid.Rows.Single(r => r.Tag == "E1");

        lampRow.Parent = "K2";

        Assert.Equal(relay.Id, session.Store!.Current.Devices.Values.Single(d => d.Tag == "E1").ParentId);
        Assert.Null(lampRow.Error);
    }

    [Fact]
    public void EditingParent_WithAnUnknownTag_IsRejected()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Parent = "NOSUCHTAG";

        Assert.Null(session.Store!.Current.Devices.Values.Single().ParentId);
        Assert.NotNull(row.Error);
    }

    [Fact]
    public void EditingParent_ToItself_IsRejected()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        var row = Assert.Single(grid.Rows);

        row.Parent = "E1";

        Assert.Null(session.Store!.Current.Devices.Values.Single().ParentId);
        Assert.NotNull(row.Error);
    }

    [Fact]
    public void UndoOutsideTheGrid_RefreshesTheRows()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);
        grid.Rows.Single().Description = "Left headlamp";

        session.Store!.Undo();

        Assert.Equal(string.Empty, grid.Rows.Single().Description);
    }

    [Fact]
    public void PasteRows_AppliesTsvColumnsInOrder_StartingAtTheGivenRow()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("E2", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);

        var errors = grid.PasteRows(0, "F1\tLeft headlamp\t\t\t\nF2\tRight headlamp\t\t\t\n");

        Assert.Empty(errors);
        var devices = session.Store!.Current.Devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal).ToList();
        Assert.Equal(["F1", "F2"], devices.Select(d => d.Tag));
        Assert.Equal(["Left headlamp", "Right headlamp"], devices.Select(d => d.Description));
    }

    [Fact]
    public void PasteRows_BeyondTheLastRow_StopsWithoutError()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);

        var errors = grid.PasteRows(0, "F1\tOnly row\nF2\tIgnored, no such row\n");

        Assert.Empty(errors);
        Assert.Equal("F1", session.Store!.Current.Devices.Values.Single().Tag);
    }

    [Fact]
    public void PasteRows_WithAnInvalidCell_ReportsTheRowAndKeepsApplyingOtherRows()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("E2", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(session);

        var errors = grid.PasteRows(0, "F1\t\tnot-a-part-id\t\t\nF2\tStill applied\t\t\t\n");

        Assert.Single(errors);
        var devices = session.Store!.Current.Devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal).ToList();
        Assert.Equal("Still applied", devices.Single(d => d.Tag == "F2").Description);
    }
}
