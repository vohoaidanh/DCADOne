// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.App.Tests;

/// <summary>M5-T13's built-in registrations: the General settings page and the Wires view.</summary>
public sealed class SettingsAndWireListTests
{
    private sealed class NoDialogs : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private static AppSettingsStore NewSettings() =>
        new(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));

    [Fact]
    public void GeneralSettings_SaveTheAutosaveIntervalAndUndoLimit_Clamped_AndKeepOtherSettings()
    {
        var store = NewSettings();
        store.Save(new AppSettings { Language = "vi" });
        var page = new GeneralSettingsViewModel(store);
        Assert.Equal((5m, 200m), (page.AutosaveMinutes, page.UndoLimit));

        page.AutosaveMinutes = 10;
        page.UndoLimit = 0; // below the minimum of 1

        var saved = store.Load();
        Assert.Equal((10, 1, "vi"), (saved.AutosaveMinutes, saved.UndoLimit, saved.Language));
    }

    [Fact]
    public void WireList_ShowsEveryWireByNumber_AndFollowsTheDocument()
    {
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", PartId = TestParts.Lamp.Id }));
        store.Execute(new AddDevice(new Device { Id = e2, Tag = "E2", PartId = TestParts.Lamp.Id }));
        var session = new ProjectSessionViewModel(new NoDialogs(), NewSettings()) { Store = store };
        var list = new WireListViewModel(session);
        Assert.Empty(list.Rows);

        store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "10", A = new PinRef(e1, "X1", "1"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 0.75, Color = "RD" }));
        store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "2", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "2"), CsaMm2 = 0.5, Color = "BK", SignalName = "GND" }));

        Assert.Equal(["2", "10"], list.Rows.Select(r => r.Number));
        Assert.Equal(("E1.X1.2", "E2.X1.2", "0.5", "BK", "GND"), (list.Rows[0].From, list.Rows[0].To, list.Rows[0].Csa, list.Rows[0].Color, list.Rows[0].Signal));
    }
}
