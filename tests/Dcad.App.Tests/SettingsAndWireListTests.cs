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
using Dcad.Modules.Schematic.Wires;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>M5-T13's General settings page, and the Wires table (now the Schematic module's document kind, U2.5).</summary>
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
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        store.Execute(new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        var host = new TestHost { Store = store };
        using var list = new WireListViewModel(host);
        Assert.Empty(list.Rows);

        store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "10", A = new PinRef(e1, "X1", "1"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 0.75, Color = "RD" }));
        var ten = Assert.Single(list.Rows);
        store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "2", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "2"), CsaMm2 = 0.5, Color = "BK", SignalName = "GND" }));

        Assert.Equal(["2", "10"], list.Rows.Select(r => r.Number));
        Assert.Same(ten, list.Rows[1]); // reconciled in place: an unchanged row keeps its instance (grid selection)
        Assert.Equal(("E1.X1.2", "E2.X1.2", "0.5", "BK", "GND"), (list.Rows[0].From, list.Rows[0].To, list.Rows[0].Csa, list.Rows[0].Color, list.Rows[0].Signal));
    }

    [Fact]
    public void WireList_FollowsTheOpenProject_AndStopsListeningWhenDisposed()
    {
        var first = new DocumentStore(ProjectDocument.Create("A", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var second = new DocumentStore(ProjectDocument.Create("B", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        second.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        second.Execute(new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        second.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "1", A = new PinRef(e1, "X1", "1"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 0.5, Color = "RD" }));
        var host = new TestHost { Store = first };
        var list = new WireListViewModel(host);

        host.Open(second);
        Assert.Single(list.Rows);

        list.Dispose();
        host.Open(second); // a closed tab's list no longer follows the project or its edits
        second.Undo();

        Assert.Empty(list.Rows);
        Assert.Equal(0, host.StoreChangedListeners);
    }

    [Fact]
    public void WireList_WhileHidden_CatchesUpOnlyWhenShown_AndIgnoresUnrelatedEdits()
    {
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        store.Execute(new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "1", A = new PinRef(e1, "X1", "1"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 0.5, Color = "RD" }));
        using var list = new WireListViewModel(new TestHost { Store = store });
        var row = Assert.Single(list.Rows);

        store.Execute(new Dcad.Core.Commands.Sheets.AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A4LandscapeId }));
        Assert.Same(row, Assert.Single(list.Rows)); // a sheet is not shown in the table

        list.IsShown = false;
        store.Execute(new RenameDeviceTag(e1, "K1"));
        Assert.Equal("E1.X1.1", list.Rows[0].From); // hidden: not followed yet

        list.IsShown = true;
        Assert.Equal("K1.X1.1", list.Rows[0].From); // a device rename changes the wire's end
    }

    /// <summary>The host as a module sees it: the open project and its change notification.</summary>
    private sealed class TestHost : IUiHost
    {
        public event EventHandler? StoreChanged;

        public Dcad.Sdk.Library.ILibraryService Library { get; } = new Dcad.App.Parts.FixedLibraryService(Dcad.Core.Library.InMemoryPartCatalog.Empty);

        public event EventHandler? ActiveCommandChanged
        {
            add { }
            remove { }
        }

        public event EventHandler? ActiveDocumentChanged
        {
            add { }
            remove { }
        }

        public event EventHandler? DrawingModesChanged
        {
            add { }
            remove { }
        }

        public string? ActiveCommand => null;

        public string? LastCommand => null;

        public DocumentRef? ActiveDocument => null;

        public DrawingModes DrawingModes => default;

        public void ShowToolOptions(Func<object>? content)
        {
        }

        public void ShowNavigationTab(string tabId)
        {
        }

        public void CloseView(string viewId, string? key = null)
        {
        }

        public bool RevealSelection() => false;

        public event EventHandler<DocumentRef>? DocumentClosed
        {
            add { }
            remove { }
        }

        public void RunCommand(string commandLine)
        {
        }

        public Task ShowDialogAsync(object dialog) => Task.CompletedTask;

        public DocumentStore? Store { get; set; }

        public int StoreChangedListeners => StoreChanged?.GetInvocationList().Length ?? 0;

        public IUiSelection Selection => throw new NotSupportedException();

        public void Open(DocumentStore store)
        {
            Store = store;
            StoreChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Report(string message)
        {
        }

        public void OpenView(string viewId, string? key = null)
        {
        }

        public void Ask(string commandName, string prompt, Func<string, string?> answer)
        {
        }
    }
}
