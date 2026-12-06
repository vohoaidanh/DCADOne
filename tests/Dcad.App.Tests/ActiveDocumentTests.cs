// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Wires;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>U2.5 b3b: the document the user works in, closing and titling tabs, and the drawing modes, as the host
/// tells modules - and the shell's own active sheet following the same signal.</summary>
public sealed class ActiveDocumentTests
{
    private const string SheetView = "schematic.page"; // the Schematic module's page kind

    private sealed record Setup(MainWindowViewModel Shell, DocumentStore Store, SheetId Sheet1, SheetId Sheet2);

    private static Setup NewSetup()
    {
        var sheet1 = SheetId.New();
        var sheet2 = SheetId.New();
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = sheet1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = sheet2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return new Setup(shell, store, sheet1, sheet2);
    }

    private static IDockable Tab(MainWindowViewModel shell, string id) =>
        Assert.Single(Dockables(shell.Layout!), d => d.Id == id);

    private static IEnumerable<IDockable> Dockables(IDockable dockable)
    {
        yield return dockable;
        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children.SelectMany(Dockables))
            {
                yield return child;
            }
        }
    }

    private static void Activate(IDockable tab) => ((IDock)tab.Owner!).Factory!.SetActiveDockable(tab);

    [AvaloniaFact]
    public void TheLibraryManager_TakesTheWholeWidth_AndGivesTheColumnsBack()
    {
        var s = NewSetup();
        Assert.True(s.Shell.IsProjectPaneVisible);
        Assert.True(s.Shell.IsPropertiesPaneVisible);

        s.Shell.OpenView("library.manager"); // D-69
        Assert.Equal(new DocumentRef("library.manager", null), s.Shell.Host.ActiveDocument);
        Assert.False(s.Shell.IsLeftDocked);
        Assert.False(s.Shell.IsRightDocked);
        Assert.True(s.Shell.IsProjectPaneVisible); // the user's own choice is kept (and saved) as it was

        s.Shell.ToggleFocusModeCommand.Execute(null); // focus mode inside the manager, then a page, then out of it
        Activate(Tab(s.Shell, "View:schematic.page:" + s.Sheet1));
        s.Shell.ToggleFocusModeCommand.Execute(null);
        Assert.True(s.Shell.IsLeftDocked);
        Assert.True(s.Shell.IsRightDocked);

        s.Shell.OpenView("library.manager");
        s.Shell.ToggleRightColumnCommand.Execute(null); // Properties docked again beside the manager
        Assert.True(s.Shell.IsRightDocked);
        Assert.False(s.Shell.IsLeftDocked);
    }

    [AvaloniaFact]
    public void ATableTab_IsTheActiveDocument_AndLeavesNoActiveSheetBehindIt()
    {
        var s = NewSetup();
        var page = new DocumentRef(SheetView, s.Sheet1.ToString());
        Assert.Equal(page, s.Shell.Host.ActiveDocument);
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId);
        var changes = 0;
        s.Shell.Host.ActiveDocumentChanged += (_, _) => changes++;

        s.Shell.OpenView(WiresDocumentKind.KindId);
        Assert.Equal(new DocumentRef(WiresDocumentKind.KindId, null), s.Shell.Host.ActiveDocument);
        Assert.Null(s.Shell.ActiveSheet); // ROTATE, DELETE... no longer act on the page hidden behind the table

        Activate(Tab(s.Shell, "View:schematic.page:" + s.Sheet1)); // the user clicks the page's tab
        Assert.Equal(page, s.Shell.Host.ActiveDocument);
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId);

        Activate(Tab(s.Shell, "View:" + DevicesDocumentKind.KindId));
        Assert.Equal(new DocumentRef(DevicesDocumentKind.KindId, null), s.Shell.Host.ActiveDocument);
        Assert.Null(s.Shell.ActiveSheet);
        Assert.Equal(3, changes);
    }

    [AvaloniaFact]
    public void CloseView_ClosesThatTab_AndTheActiveDocumentMovesOn()
    {
        var s = NewSetup();
        s.Shell.OpenView(WiresDocumentKind.KindId);

        s.Shell.Host.CloseView(WiresDocumentKind.KindId);

        Assert.DoesNotContain(Dockables(s.Shell.Layout!), d => d.Id == "View:" + WiresDocumentKind.KindId);
        Assert.NotEqual(new DocumentRef(WiresDocumentKind.KindId, null), s.Shell.Host.ActiveDocument);
        Assert.NotNull(s.Shell.Host.ActiveDocument); // the tab Dock shows next, not "no document"

        s.Shell.Host.CloseView(SheetView, s.Sheet1.ToString());
        Assert.DoesNotContain(Dockables(s.Shell.Layout!), d => d.Id == "View:schematic.page:" + s.Sheet1);
        Assert.DoesNotContain(s.Shell.OpenSheets, e => e.SheetId == s.Sheet1);
    }

    [AvaloniaFact]
    public void ASheetTab_IsRenamedWithItsSheet_EvenInTheBackground()
    {
        var s = NewSetup();
        s.Shell.OpenSheet(s.Sheet2);
        s.Shell.OpenSheet(s.Sheet1); // sheet 2's tab is behind, its content never created

        Assert.True(s.Store.Execute(new RenameSheet(s.Sheet2, "Lamps")).Succeeded);

        Assert.Equal("2 Lamps", Tab(s.Shell, "View:schematic.page:" + s.Sheet2).Title);
    }

    [AvaloniaFact]
    public void TheDrawingModes_AreTheStatusBarToggles_AndModulesHearWhenTheyChange()
    {
        var s = NewSetup();
        var before = s.Shell.Host.DrawingModes;
        Assert.Equal(new DrawingModes(s.Shell.IsGridEnabled, s.Shell.IsSnapEnabled, s.Shell.IsOrthoEnabled), before);
        var changes = 0;
        s.Shell.Host.DrawingModesChanged += (_, _) => changes++;

        s.Shell.ToggleOrthoCommand.Execute(null);

        Assert.Equal(before with { Ortho = !before.Ortho }, s.Shell.Host.DrawingModes);
        Assert.Equal(1, changes);
    }

    [AvaloniaFact]
    public void TheDrawingAids_FollowTheActiveDocumentsKind()
    {
        var s = NewSetup();
        Assert.True(s.Shell.ShowsGridField && s.Shell.ShowsSnapField && s.Shell.ShowsOrthoField);

        s.Shell.OpenView(WiresDocumentKind.KindId); // a table: no drawing aids (SH-13)
        Assert.False(s.Shell.ShowsGridField || s.Shell.ShowsSnapField || s.Shell.ShowsOrthoField);

        s.Shell.OpenSheet(s.Sheet2);
        Assert.True(s.Shell.ShowsGridField);
    }

    [AvaloniaFact]
    public void AModuleSelectsASymbolOnAPage_AndRevealsIt_ThroughTheHost()
    {
        var s = NewSetup();
        var e1 = DeviceId.New();
        var symbol = SymbolInstanceId.New();
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        Assert.True(s.Store.Execute(new PlaceSymbol(s.Sheet2, new SymbolInstance { Id = symbol, DeviceId = e1, Position = new Point2(100, 100) })).Succeeded);
        var selection = s.Shell.Host.Selection;

        selection.SelectEntities(new SelectionTarget { Symbols = new HashSet<SymbolInstanceId> { symbol, SymbolInstanceId.New() }, Sheet = s.Sheet2 });

        Assert.Equal([symbol], selection.Symbols); // an id the project does not have is dropped
        Assert.Equal([e1], selection.Devices); // a symbol's device is selected too, as a canvas pick does
        Assert.Equal(s.Sheet2, selection.Sheet);
        Assert.Same(s.Shell.Host, selection.ChangeOrigin); // no origin named: the host's

        Assert.True(s.Shell.Host.RevealSelection()); // sheet 1 is active, the symbol is drawn on sheet 2
        Assert.Equal(new DocumentRef(SheetView, s.Sheet2.ToString()), s.Shell.Host.ActiveDocument);

        selection.SelectEntities(new SelectionTarget { Devices = new HashSet<DeviceId> { DeviceId.New() } });
        Assert.Empty(selection.Devices);
        Assert.False(s.Shell.Host.RevealSelection()); // nothing selected is drawn anywhere

        s.Shell.OpenSheet(s.Sheet1);
        selection.SelectEntities(new SelectionTarget { Sheet = s.Sheet2 });
        Assert.True(s.Shell.Host.RevealSelection()); // a page alone opens that page
        Assert.Equal(new DocumentRef(SheetView, s.Sheet2.ToString()), s.Shell.Host.ActiveDocument);
    }

    [AvaloniaFact]
    public void ASymbolOrPageGivenByReference_CountsAsOneGivenByItsTypedSet()
    {
        var s = NewSetup();
        var e1 = DeviceId.New();
        var symbol = SymbolInstanceId.New();
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        Assert.True(s.Store.Execute(new PlaceSymbol(s.Sheet2, new SymbolInstance { Id = symbol, DeviceId = e1, Position = new Point2(100, 100) })).Succeeded);
        var selection = s.Shell.Host.Selection;

        selection.SelectEntities(new SelectionTarget { Entities = new HashSet<EntityRef> { EntityRef.Of(symbol), EntityRef.Of(SymbolInstanceId.New()), EntityRef.Of(s.Sheet2) } });

        Assert.Equal([symbol], selection.Symbols);
        Assert.Equal([e1], selection.Devices); // a symbol's device comes with it, however the symbol was named
        Assert.Equal(s.Sheet2, selection.Sheet);

        // The typed page wins, and the selection never holds two pages.
        selection.SelectEntities(new SelectionTarget { Sheet = s.Sheet1, Entities = new HashSet<EntityRef> { EntityRef.Of(s.Sheet2) } });

        Assert.Equal(s.Sheet1, selection.Sheet);
        Assert.Equal([EntityRef.Of(s.Sheet1)], selection.Entities);
    }

    [AvaloniaFact]
    public void Reveal_PrefersThePageTheSelectionNames_OverTheActivePage()
    {
        var s = NewSetup();
        var e1 = DeviceId.New();
        var onPage2 = SymbolInstanceId.New();
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        Assert.True(s.Store.Execute(new PlaceSymbol(s.Sheet1, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = e1, Position = new Point2(100, 100) })).Succeeded);
        Assert.True(s.Store.Execute(new PlaceSymbol(s.Sheet2, new SymbolInstance { Id = onPage2, DeviceId = e1, Position = new Point2(100, 100) })).Succeeded);
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId); // page 1 draws E1 too

        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Symbols = new HashSet<SymbolInstanceId> { onPage2 }, Sheet = s.Sheet2 });
        Assert.True(s.Shell.Host.RevealSelection());

        Assert.Equal(s.Sheet2, s.Shell.ActiveSheet?.SheetId);
    }

    /// <summary>A per-item document kind: one tab per device, titled by its tag, with a status-bar field.</summary>
    private sealed class DeviceSheetKind : IDocumentKind
    {
        public const string KindId = "test.device-sheet";

        public string Id => KindId;

        public string Workspace => TestWorkspace.WorkspaceId;

        public string Title => "Device sheet";

        public string Icon => "memory";

        public bool IsPerItem => true;

        public IReadOnlyList<string> StatusFields => [];

        public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) =>
            [.. document.Devices.Values.Select(d => new DocumentEntry(d.Id.ToString(), d.Tag))];

        public object CreateContent(IUiHost host, string? key) => new Avalonia.Controls.TextBlock();

        public string? StatusText(ProjectDocument document, string? key) =>
            key is not null && document.Devices.Values.FirstOrDefault(d => d.Id.ToString() == key) is { } device ? $"Device {device.Tag}" : null;
    }

    private sealed class TestWorkspace : IWorkspaceContribution
    {
        public const string WorkspaceId = "test.workspace";

        public string Id => WorkspaceId;

        public string Title => "Test";

        public string Icon => "science";

        public int Order => 99;

        public IReadOnlyList<string> DocumentKinds => [DeviceSheetKind.KindId];

        public IReadOnlyList<string> NavigationTabs => [];
    }

    private sealed class KindPlugin(IDocumentKind kind) : Dcad.Sdk.Plugins.IDcadPlugin
    {
        public string Id => "test.kind";

        public void Register(Dcad.Sdk.Plugins.IPluginRegistry registry)
        {
            registry.Workspaces.Add(new TestWorkspace());
            registry.DocumentKinds.Add(kind);
        }
    }

    private sealed class RecordingDialogs : Dcad.App.Services.IDialogService
    {
        public List<object> Shown { get; } = [];

        public Task ShowAsync(object dialog)
        {
            Shown.Add(dialog);
            return Task.CompletedTask;
        }
    }

    [AvaloniaFact]
    public void APerItemKindsTab_TakesItsTitleAndStatusFromTheKind_AndClosingItIsAnnounced()
    {
        var dialogs = new RecordingDialogs();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new KindPlugin(new DeviceSheetKind())],
            dialogs: dialogs);
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var e1 = DeviceId.New();
        Assert.True(store.Execute(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        shell.Session.Store = store;
        var closed = new List<DocumentRef>();
        shell.Host.DocumentClosed += (_, document) => closed.Add(document);

        shell.OpenView(DeviceSheetKind.KindId, e1.ToString());
        var tab = Tab(shell, $"View:{DeviceSheetKind.KindId}:{e1}");
        Assert.Equal("E1", tab.Title);
        Assert.Equal("Device E1", shell.PageStatus);

        Assert.True(store.Execute(new Dcad.Core.Commands.Devices.RenameDeviceTag(e1, "K1")).Succeeded);
        Assert.Equal("K1", tab.Title); // never shown, still renamed
        Assert.Equal("Device K1", shell.PageStatus);

        shell.Host.CloseView(DeviceSheetKind.KindId, e1.ToString()); // its content was never created
        Assert.Equal([new DocumentRef(DeviceSheetKind.KindId, e1.ToString())], closed);

        var dialog = new object();
        Assert.True(shell.Host.ShowDialogAsync(dialog).IsCompleted);
        Assert.Same(dialog, Assert.Single(dialogs.Shown));
    }

    [AvaloniaFact]
    public void RunCommand_RunsACommandLine_AndTheNextPageCommandsStepThroughPages()
    {
        var s = NewSetup();

        s.Shell.Host.RunCommand("NEXTPAGE");
        Assert.Equal(s.Sheet2, s.Shell.ActiveSheet?.SheetId);
        Assert.Contains("NEXTPAGE", s.Shell.CommandLine.History);

        s.Shell.PreviousSheetCommand.Execute(null); // Ctrl+PgUp steps back through the pages (no command)
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId);
    }

    [AvaloniaFact]
    public void ThePageKeys_WhileACommandWaits_ChangePageAndKeepTheCommand()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Invoke("GOTOPAGE");
        Assert.Equal("GOTOPAGE", s.Shell.CommandLine.ActiveCommandName);

        s.Shell.NextSheetCommand.Execute(null);

        Assert.Equal(s.Sheet2, s.Shell.ActiveSheet?.SheetId);
        Assert.Equal("GOTOPAGE", s.Shell.CommandLine.ActiveCommandName);
    }

    [AvaloniaFact]
    public void PlaceAgain_RemembersTheLastDevice_OnAnotherPage()
    {
        var s = NewSetup();
        var lamp = DeviceId.New();
        Assert.True(s.Store.Execute(new AddDevice(new Device { Id = lamp, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        var pages = SchematicPages.For(s.Shell.Host);
        var first = Assert.IsType<SheetEditorViewModel>(pages.Open(s.Sheet1));
        first.UsePlaceDevice(lamp);
        first.PointerDown(new Point2(50, 100));

        var second = Assert.IsType<SheetEditorViewModel>(pages.Open(s.Sheet2));
        s.Shell.CommandLine.Invoke("PLACEAGAIN");

        Assert.Equal("PLACEDEVICE", second.ActiveToolName);
        Assert.Equal(lamp, Assert.IsType<PlaceSymbolTool>(second.ActiveTool).DeviceId);
    }

    [AvaloniaFact]
    public void ThePageKeys_FromATable_OpenTheFirstPage()
    {
        var s = NewSetup();
        s.Shell.OpenView(WiresDocumentKind.KindId);

        s.Shell.NextSheetCommand.Execute(null);

        Assert.Equal(new DocumentRef(SheetView, s.Sheet1.ToString()), s.Shell.Host.ActiveDocument);
    }

    [AvaloniaFact]
    public void ThePageKeys_FromAPerItemPluginDocumentThatListsNothing_OpenTheFirstPage()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var sheet1 = SheetId.New();
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = sheet1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new UnlistedKindPlugin()]);
        shell.Session.Store = store;
        shell.OpenView(UnlistedPerItemKind.KindId, "a");
        Assert.Equal(new DocumentRef(UnlistedPerItemKind.KindId, "a"), shell.Host.ActiveDocument);

        shell.NextSheetCommand.Execute(null);

        Assert.Equal(new DocumentRef(SheetView, sheet1.ToString()), shell.Host.ActiveDocument);
    }

    private sealed class UnlistedKindPlugin : Dcad.Sdk.Plugins.IDcadPlugin
    {
        public string Id => "test.unlisted";

        public void Register(Dcad.Sdk.Plugins.IPluginRegistry registry) => registry.DocumentKinds.Add(new UnlistedPerItemKind());
    }

    /// <summary>A plugin's per-item document that keeps the default (empty) <see cref="IDocumentKind.ListDocuments"/>.</summary>
    private sealed class UnlistedPerItemKind : IDocumentKind
    {
        public const string KindId = "test.unlisted";

        public string Id => KindId;

        public string Workspace => UiScopes.AllWorkspaces;

        public string Title => "Unlisted";

        public bool IsPerItem => true;

        public object CreateContent(IUiHost host, string? key) => new Avalonia.Controls.TextBlock { Text = key };
    }

    [AvaloniaFact]
    public void AHostEventHandlerThatThrows_IsReported_AndTheOtherHandlersStillRun()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var heard = false;
        shell.Host.StoreChanged += (_, _) => throw new InvalidOperationException("plugin bug");
        shell.Host.StoreChanged += (_, _) => heard = true;

        shell.Session.Store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), CommandContext.Default);

        Assert.True(heard);
        Assert.Contains(shell.CommandLine.History, line => line.Contains("StoreChanged", StringComparison.Ordinal) && line.Contains("plugin bug", StringComparison.Ordinal));
    }
}
