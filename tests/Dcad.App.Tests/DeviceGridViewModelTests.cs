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
using Dcad.Modules.Schematic.Devices;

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
        Parts = DeviceParts.Only(partId),
        Location = location,
        ParentId = parentId,
    };

    [Fact]
    public void CR25_TheFilter_MatchesAnyText_IgnoringCase()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("K2", TestParts.Relay.Id, "ENG"), NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var (e1, k2) = (grid.Rows.Single(r => r.Tag == "E1"), grid.Rows.Single(r => r.Tag == "K2"));

        Assert.True(grid.Matches(e1) && grid.Matches(k2)); // empty: all
        grid.FilterText = "eng";
        Assert.Equal((false, true), (grid.Matches(e1), grid.Matches(k2))); // by location
        grid.FilterText = " e1 ";
        Assert.Equal((true, false), (grid.Matches(e1), grid.Matches(k2))); // by tag, trimmed
    }

    [Fact]
    public void NoOpenProject_RowsAreEmpty()
    {
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(NewSession()));

        Assert.Empty(grid.Rows);
    }

    [Fact]
    public void OpeningAProject_PopulatesOneRowPerDevice_SortedByTag()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("K2", TestParts.Relay.Id), NewDevice("E1", TestParts.Lamp.Id));

        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

        Assert.Equal(["E1", "K2"], grid.Rows.Select(r => r.Tag));
        Assert.Equal(TestParts.Lamp.Id.Value, grid.Rows[0].Part);
    }

    [Fact]
    public void AHiddenGrid_CatchesUpWhenShown_AndMirrorsTheSelectionMadeMeanwhile()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var selection = new Dcad.App.Selection.SelectionModel();
        using var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session, selection));
        grid.IsShown = false;

        var k1 = NewDevice("K1", TestParts.Relay.Id);
        session.Store!.Execute(new AddDevice(k1));
        selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [k1.Id]), origin: "canvas");

        Assert.Single(grid.Rows); // hidden: not followed yet, so the new device cannot be selected yet
        Assert.Empty(grid.SelectedRows);

        grid.IsShown = true;

        Assert.Equal(["E1", "K1"], grid.Rows.Select(r => r.Tag));
        Assert.Equal("K1", Assert.Single(grid.SelectedRows).Tag);
    }

    [Fact]
    public void AClosedGrid_StopsFollowingTheProjectAndTheSelection()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var selection = new Dcad.App.Selection.SelectionModel();
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session, selection));

        grid.Dispose();
        session.Store!.Execute(new AddDevice(NewDevice("K1", TestParts.Relay.Id)));
        selection.Select(Dcad.App.Selection.SelectionSet.Of(devices: [.. session.Store.Current.Devices.Keys]), origin: "canvas");

        Assert.Empty(grid.Rows);
        Assert.Empty(grid.SelectedRows);
    }

    [Fact]
    public void EditingDescription_RunsAnUpdateDeviceCommand_AndUndoRevertsIt()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var row = Assert.Single(grid.Rows);

        row.Description = "Left headlamp";

        Assert.Equal("Left headlamp", session.Store!.Current.Devices.Values.Single().Description);
        Assert.True(session.Store!.CanUndo);

        session.Store!.Undo();

        Assert.Equal(string.Empty, session.Store!.Current.Devices.Values.Single().Description);
    }

    [Fact]
    public void EditingAndPastingTags_AlsoRenameDefaultConnectorTags()
    {
        var session = NewSession();
        var device = NewDevice("E1", TestParts.Lamp.Id) with
        {
            HarnessConnectors = Dcad.Core.Collections.ValueDictionary<string, HarnessConnector>.Empty.Add("X1", new HarnessConnector { PortId = "X1", Tag = "E1.X1" }),
        };
        session.Store = NewStoreWithDevices(device);
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

        grid.Rows[0].Tag = "E7";
        Assert.Equal("E7.X1", session.Store!.Current.Devices[device.Id].HarnessConnectors["X1"].Tag);

        Assert.Empty(grid.PasteRows(0, "E8	Front"));
        var pasted = session.Store!.Current.Devices[device.Id];
        Assert.Equal(("E8", "Front", "E8.X1"), (pasted.Tag, pasted.Description, pasted.HarnessConnectors["X1"].Tag));
        session.Store!.Undo(); // the paste is still one step
        Assert.Equal("E7", session.Store!.Current.Devices[device.Id].Tag);
    }

    [Fact]
    public void EditingTag_RetagsTheDevice()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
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
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var row = Assert.Single(grid.Rows);

        row.Part = TestParts.Relay.Id.Value;

        Assert.Equal(TestParts.Relay.Id, DeviceParts.MainId(session.Store!.Current.Devices.Values.Single()));
        Assert.Null(row.Error);
    }

    [Fact]
    public void EditingPart_WithText_ThatIsNotAPartId_IsRejected_AndLeavesTheDeviceUnchanged()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var row = Assert.Single(grid.Rows);

        row.Part = "not-a-part-id";

        Assert.Equal(TestParts.Lamp.Id, DeviceParts.MainId(session.Store!.Current.Devices.Values.Single()));
        Assert.NotNull(row.Error);
        Assert.False(session.Store!.CanUndo);
    }

    [Fact]
    public void EditingLocation_EmptyText_ClearsIt()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id, location: "FR"));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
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
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var lampRow = grid.Rows.Single(r => r.Tag == "E1");

        lampRow.Parent = "K2";

        Assert.Equal(relay.Id, session.Store!.Current.Devices.Values.Single(d => d.Tag == "E1").ParentId);
        Assert.Null(lampRow.Error);
    }

    [Fact]
    public void EditingParent_MatchesTheTagCaseInsensitively()
    {
        var session = NewSession();
        var relay = NewDevice("K2", TestParts.Relay.Id);
        session.Store = NewStoreWithDevices(relay, NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

        grid.Rows.Single(r => r.Tag == "E1").Parent = "k2";

        Assert.Equal(relay.Id, session.Store!.Current.Devices.Values.Single(d => d.Tag == "E1").ParentId);
    }

    [Fact]
    public void EditingParent_WithAnUnknownTag_IsRejected()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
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
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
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
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        grid.Rows.Single().Description = "Left headlamp";

        session.Store!.Undo();

        Assert.Equal(string.Empty, grid.Rows.Single().Description);
    }

    [Fact]
    public void PasteRows_AppliesTsvColumnsInOrder_StartingAtTheGivenRow()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("E2", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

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
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

        var errors = grid.PasteRows(0, "F1\tOnly row\nF2\tIgnored, no such row\n");

        Assert.Empty(errors);
        Assert.Equal("F1", session.Store!.Current.Devices.Values.Single().Tag);
    }

    [Fact]
    public void PasteRows_WithAnInvalidCell_AppliesNothing_AndReportsItInLastError()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("E2", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var before = session.Store!.Current;

        var errors = grid.PasteRows(0, "F1\t\tnot-a-part-id\t\t\nF2\tValid on its own\t\t\t\n");

        Assert.Single(errors);
        Assert.Same(before, session.Store!.Current);
        Assert.False(session.Store!.CanUndo);
        Assert.NotNull(grid.LastError);
        Assert.Contains("not-a-part-id", grid.LastError);
    }

    [Fact]
    public void PasteRows_ManyCells_IsASingleUndoStep()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("E2", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var before = session.Store!.Current;

        grid.PasteRows(0, "F1\tLeft\t\tFR\t\nF2\tRight\t\tFR\t\n");
        session.Store!.Undo();

        Assert.Equal(before, session.Store!.Current);
        Assert.False(session.Store!.CanUndo);
        Assert.Null(grid.LastError);
    }

    [Fact]
    public void PasteRows_WhitespaceOnlyTagOrPartCell_LeavesTheFieldUnchanged()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

        var errors = grid.PasteRows(0, "   \tFrom Excel\t  \t\t\n");

        Assert.Empty(errors);
        var device = session.Store!.Current.Devices.Values.Single();
        Assert.Equal("E1", device.Tag);
        Assert.Equal(TestParts.Lamp.Id, DeviceParts.MainId(device));
        Assert.Equal("From Excel", device.Description);
    }

    [Fact]
    public void PasteRows_ParentCell_ResolvesAgainstExistingTags()
    {
        var session = NewSession();
        var relay = NewDevice("K2", TestParts.Relay.Id);
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), relay);
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));

        var errors = grid.PasteRows(0, "\t\t\t\tK2\n");

        Assert.Empty(errors);
        Assert.Equal(relay.Id, session.Store!.Current.Devices.Values.Single(d => d.Tag == "E1").ParentId);
    }

    [Fact]
    public void EditingACell_KeepsTheSameRowObjects_SoTheGridKeepsItsSelection()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("K2", TestParts.Relay.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var rowsBefore = grid.Rows.ToList();

        rowsBefore[0].Description = "Left headlamp";

        Assert.Equal(rowsBefore, grid.Rows);
        Assert.Same(rowsBefore[0], grid.Rows[0]);
    }

    [Fact]
    public void RetaggingARow_MovesTheSameRowObjectToItsNewSortedPosition()
    {
        var session = NewSession();
        session.Store = NewStoreWithDevices(NewDevice("E1", TestParts.Lamp.Id), NewDevice("K2", TestParts.Relay.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var lampRow = grid.Rows[0];

        lampRow.Tag = "Z9";

        Assert.Equal(["K2", "Z9"], grid.Rows.Select(r => r.Tag));
        Assert.Same(lampRow, grid.Rows[1]);
    }

    [Fact]
    public void DeletingADevice_RemovesOnlyItsRow()
    {
        var session = NewSession();
        var lamp = NewDevice("E1", TestParts.Lamp.Id);
        session.Store = NewStoreWithDevices(lamp, NewDevice("K2", TestParts.Relay.Id));
        var grid = new DeviceGridViewModel(ShellTestExtensions.Host(session));
        var relayRow = grid.Rows[1];

        session.Store!.Execute(new DeleteDevice(lamp.Id));

        Assert.Same(relayRow, Assert.Single(grid.Rows));
    }
}
