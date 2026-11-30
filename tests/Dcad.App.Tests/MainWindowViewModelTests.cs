// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Commands;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>M5-T2: panel open/close, theme, language and status-bar toggles, each persisted.</summary>
public sealed class MainWindowViewModelTests
{
    private static string NewTempPath() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");

    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public string? NewProjectFolder { get; set; }

        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult(NewProjectFolder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private static bool ContainsId(IRootDock root, string id) =>
        Flatten(root).Contains(id);

    private static IEnumerable<string> Flatten(IDockable dockable)
    {
        yield return dockable.Id;

        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var id in children.SelectMany(Flatten))
            {
                yield return id;
            }
        }
    }

    private static IDockable? FindDockable(IDockable dockable, string id)
    {
        if (dockable.Id == id)
        {
            return dockable;
        }

        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children)
            {
                if (FindDockable(child, id) is { } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    [Fact]
    public void TheSchematicWorkspace_ComesFromItsModule_AndIsActive()
    {
        // ADR 0016 / U2.5 slice a: the workspace selector lists the registered workspaces; the schematic's id is the
        // scope its typed commands resolve in.
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));

        var workspace = Assert.Single(viewModel.Workspaces);
        Assert.Equal(SchematicModule.WorkspaceId, workspace.Id);
        Assert.Equal(SchematicStrings.WorkspaceTitle, workspace.Title);
        Assert.True(workspace.IsActive);
        Assert.Equal(Dcad.Modules.Schematic.SchematicModule.WorkspaceId, viewModel.ActiveWorkspace);
        Assert.Contains(viewModel.Plugins.Workspaces, w => w.Id == SchematicModule.WorkspaceId);
    }

    [Fact]
    public void TheDock_HoldsOnlyTheDocuments_ThePanelsAreShellRegions()
    {
        // docs/ui D-09 / SH-12: left column and Output are fixed shell regions, not dock panes.
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));

        Assert.True(ContainsId(viewModel.Layout, "Documents"));
        Assert.False(ContainsId(viewModel.Layout, "ProjectPane"));
        Assert.False(ContainsId(viewModel.Layout, "MessagesPane"));
    }

    [Fact]
    public void ToggleLeftColumn_HidesAndShowsIt_AndPersistsTheState()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));
        Assert.True(viewModel.IsProjectPaneVisible);

        viewModel.ToggleLeftColumnCommand.Execute(null);

        Assert.False(viewModel.IsProjectPaneVisible);
        Assert.False(new AppSettingsStore(path).Load().ShowProjectPane);

        viewModel.ToggleLeftColumnCommand.Execute(null);
        Assert.True(viewModel.IsProjectPaneVisible);
    }

    [Fact]
    public void LoadingSettings_WithOutputOpen_StartsWithItOpen_AndClosingItPersists()
    {
        var path = NewTempPath();
        new AppSettingsStore(path).Save(new AppSettings { OutputOpen = true });

        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));
        Assert.True(viewModel.Output.IsOpen);

        viewModel.Output.ToggleOpenCommand.Execute(null);

        Assert.False(new AppSettingsStore(path).Load().OutputOpen);
    }

    [Fact]
    public void Output_StartsCollapsed_OnTheOutputTab()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));

        Assert.False(viewModel.Output.IsOpen);
        Assert.Equal(OutputViewModel.OutputTabId, viewModel.Output.SelectedTab.Id);
        // The module's Find results (DP-G3) is a panel placed Bottom: an Output tab after the shell's own.
        Assert.Equal(["output", "drc", "history", "Panel:schematic.find"], viewModel.Output.Tabs.Select(t => t.Id));
    }

    [Fact]
    public void ClickingAnOutputTab_OpensIt_ClickingItAgain_Collapses()
    {
        var output = new MainWindowViewModel(new AppSettingsStore(NewTempPath())).Output;
        var drc = output.Tabs.Single(t => t.Id == OutputViewModel.DrcTabId);

        output.SelectTabCommand.Execute(drc);
        Assert.True(output.IsOpen);
        Assert.Same(drc, output.SelectedTab);
        Assert.Single(output.Tabs, t => t.IsSelected);

        output.SelectTabCommand.Execute(drc);
        Assert.False(output.IsOpen);
    }

    [Fact]
    public void SelectingANavigationTab_SelectsOnlyIt_AndShowsTheLeftColumn()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));
        viewModel.IsProjectPaneVisible = false;
        var design = viewModel.NavTabs.Single(t => t.Id == "schematic.design");

        viewModel.SelectNavTabAtCommand.Execute("2"); // Ctrl+2

        Assert.Same(design, viewModel.SelectedNavTab);
        Assert.Single(viewModel.NavTabs, t => t.IsSelected);
        Assert.True(viewModel.IsProjectPaneVisible);
        Assert.Equal(["schematic.project", "schematic.design"], viewModel.NavTabs.Take(2).Select(t => t.Id)); // the navigators first (CR-10)
    }

    [Fact]
    public void TheRibbon_MarksSelectActive_WhenNoCommandRuns()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));
        var sheet = new Dcad.Core.Model.Sheet { Id = Dcad.Core.SheetId.New(), Number = 1, PlotFrameId = Dcad.Core.Model.PlotFrameDefaults.A3LandscapeId };
        var store = new Dcad.Core.Commands.DocumentStore(Dcad.Core.Model.ProjectDocument.Create("Test", DateTimeOffset.UtcNow), Dcad.Core.Commands.CommandContext.Default);
        Assert.True(store.Execute(new Dcad.Core.Commands.Sheets.AddSheet(sheet)).Succeeded);
        viewModel.Session.Store = store; // opens the first page

        var active = viewModel.Ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).Where(i => i.IsActive).ToList();
        Assert.NotEmpty(active);
        Assert.All(active, i => Assert.Equal("SELECT", i.CommandName, ignoreCase: true));
    }

    [AvaloniaFact]
    public void SettingTheme_PersistsIt()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        viewModel.SetThemeDarkCommand.Execute(null);

        Assert.Equal(AppTheme.Dark, viewModel.Theme);
        Assert.Equal(AppTheme.Dark, new AppSettingsStore(path).Load().Theme);
    }

    [Fact]
    public void SettingLanguage_PersistsItAndShowsARestartNotice()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));
        Assert.Null(viewModel.LanguageChangeNotice);

        viewModel.SetLanguageVietnameseCommand.Execute(null);

        Assert.Equal("vi", viewModel.Language);
        Assert.NotNull(viewModel.LanguageChangeNotice);
        Assert.Equal("vi", new AppSettingsStore(path).Load().Language);
    }

    [Fact]
    public void SettingLanguage_ToTheCurrentLanguage_DoesNotShowARestartNotice()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));

        viewModel.SetLanguageEnglishCommand.Execute(null);

        Assert.Null(viewModel.LanguageChangeNotice);
    }

    [Fact]
    public void ToggleGridSnapOrthoCommands_FlipTheCorrespondingFlag()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));

        viewModel.ToggleGridCommand.Execute(null);
        viewModel.ToggleSnapCommand.Execute(null);
        viewModel.ToggleOrthoCommand.Execute(null);

        Assert.False(viewModel.IsGridEnabled);
        Assert.False(viewModel.IsSnapEnabled);
        Assert.True(viewModel.IsOrthoEnabled);
    }

    [Fact]
    public async Task UndoRedoCommands_CanExecuteTracksTheOpenProjectsHistory()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.RedoCommand.CanExecute(null));

        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);
        Assert.False(viewModel.UndoCommand.CanExecute(null));

        viewModel.Session.Store!.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 10, PlotFrameId = PlotFrameDefaults.A4LandscapeId }));

        Assert.True(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.RedoCommand.CanExecute(null));

        viewModel.UndoCommand.Execute(null);

        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.True(viewModel.RedoCommand.CanExecute(null));
    }

    [AvaloniaFact] // the module's New device window needs the UI thread
    public async Task NewDevice_WithoutAProject_IsSaid_ThenOpensTheModulesDialogOnIt()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var windows = new NewDeviceDialogs();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, dialogs: windows);

        viewModel.CommandLine.Invoke("NEWDEVICE");
        Assert.Empty(windows.Shown);

        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);
        viewModel.CommandLine.Invoke("NEWDEVICE");

        Assert.Single(windows.Shown);
    }

    private sealed class BrokenWindows : Dcad.App.Services.IDialogService
    {
        public Task ShowAsync(object dialog) => throw new InvalidOperationException("no window");
    }

    [AvaloniaFact] // the module's New device window needs the UI thread
    public async Task NewDevice_ADialogThatFails_IsReported_NotLost()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, dialogs: new BrokenWindows());
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);

        viewModel.CommandLine.Invoke("NEWDEVICE");

        Assert.True(viewModel.CommandLine.Log.Lines[^1].IsError);
    }

    [AvaloniaFact] // the module's New device window needs the UI thread
    public async Task NewDeviceAlias_OnTheCommandLine_OpensTheSameDialog_AndIUiHostNewDevice_WithThePart()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var windows = new NewDeviceDialogs();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, library: TestParts.Catalog, dialogs: windows);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);

        viewModel.CommandLine.Invoke("ND");
        viewModel.Host.NewDevice(TestParts.Relay.Id); // D-74: the Library Manager's New device

        Assert.Equal(2, windows.Shown.Count);
        Assert.Null(windows.Shown[0].Part);
        Assert.Equal(TestParts.Relay.Id, windows.Shown[1].Part?.Id);
    }

    [AvaloniaFact]
    public async Task NewDevice_ChoosePart_ThenCancel_ComesBackOnce_AndOffersPartsWithDynamicPins()
    {
        // Review of CR-12: a cancelled (or unchanged) part choice must not send the user round again, and DL-10 must offer
        // the parts New device asks a pin count for (a ground point has a dynamic port).
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var offeredGround = false;
        var asked = 0;
        var windows = new NewDeviceDialogs(
            dialog =>
            {
                if (asked++ == 0)
                {
                    dialog.ChoosePartCommand.Execute(null);
                }
            },
            other =>
            {
                if (other is Dcad.Modules.Schematic.Navigation.CatalogSelectionDialog { DataContext: Dcad.Modules.Schematic.Navigation.CatalogSelectionViewModel selection })
                {
                    offeredGround = selection.Rows.Any(r => Equals(r.Key, Dcad.Core.Library.BuiltInParts.GroundPoint));
                    Assert.Equal(SchematicStrings.CatalogChoose, selection.AcceptLabel); // and nothing is chosen: Cancel
                }
            });
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, library: TestParts.Catalog, dialogs: windows);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);

        viewModel.CommandLine.Invoke("NEWDEVICE");

        Assert.True(offeredGround);
        Assert.Equal(2, windows.Shown.Count); // the dialog, the part choice cancelled, the dialog again - then it ends
        Assert.False(windows.Last!.WantsPart);
    }

    [AvaloniaFact] // the Devices tab's content is an Avalonia control (a module document since U2.5)
    public async Task CreatingADeviceInTheDialog_ShowsUpInTheDevicesGrid_WithALibraryPart()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var windows = new NewDeviceDialogs(dialog =>
        {
            Assert.True(dialog.Select(TestParts.Relay.Id));
            dialog.CreateCommand.Execute(null);
        });
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, library: TestParts.Catalog, dialogs: windows);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);

        viewModel.CommandLine.Invoke("NEWDEVICE");

        var row = Assert.Single(viewModel.DeviceGrid().Rows);
        Assert.Equal("K1", row.Tag);
        Assert.True(viewModel.Session.IsDirty);
        Assert.True(viewModel.Session.Store!.Current.LocalParts.ContainsKey(TestParts.Relay.Id));
    }

    private static async Task<MainWindowViewModel> WithNewProject()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, library: TestParts.Catalog);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);
        return viewModel;
    }

    [AvaloniaFact]
    public async Task NewSheet_AddsTheSheet_OpensItsTab_AndMakesItTheActiveSheet()
    {
        var viewModel = await WithNewProject();
        Assert.Equal(1, viewModel.Session.Store!.Current.Sheets[viewModel.ActiveSheet!.SheetId].Number); // a new project opens on its page 1

        viewModel.NewSheetCommand.Execute(null);

        var sheet = viewModel.Session.Store!.Current.Sheets.Values.Single(s => s.Number == 2);
        Assert.Equal(sheet.Id, viewModel.ActiveSheet?.SheetId);
        Assert.True(ContainsId(viewModel.Layout, "View:schematic.page:" + sheet.Id));
    }

    [AvaloniaFact]
    public async Task OpeningAnOpenSheetAgain_ReusesItsTab()
    {
        var viewModel = await WithNewProject();
        var first = viewModel.ActiveSheet!;

        Assert.Same(first, viewModel.OpenSheet(first.SheetId));
        Assert.Single(viewModel.OpenSheets);
    }

    [AvaloniaFact]
    public async Task UndoingTheSheet_ClosesItsTab()
    {
        var viewModel = await WithNewProject();
        viewModel.NewSheetCommand.Execute(null);
        var sheetId = viewModel.ActiveSheet!.SheetId;

        viewModel.Session.Undo();

        Assert.NotEqual(sheetId, viewModel.ActiveSheet?.SheetId);
        Assert.DoesNotContain(viewModel.OpenSheets, s => s.SheetId == sheetId);
        Assert.False(ContainsId(viewModel.Layout, "View:schematic.page:" + sheetId));
    }

    [AvaloniaFact]
    public async Task OpeningAProjectWithSheets_OpensTheFirstSheet()
    {
        var builder = await WithNewProject();
        builder.NewSheetCommand.Execute(null);
        builder.NewSheetCommand.Execute(null);
        await builder.Session.SaveProjectCommand.ExecuteAsync(null);

        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), new FakeProjectDialogService(), library: TestParts.Catalog);
        await viewModel.Session.OpenRecentCommand.ExecuteAsync(builder.Session.ProjectFolder!);

        Assert.Equal(1, viewModel.Session.Store!.Current.Sheets[viewModel.ActiveSheet!.SheetId].Number);
    }

    [AvaloniaFact]
    public async Task StatusBarToggles_ReachTheOpenSheets()
    {
        var viewModel = await WithNewProject();
        viewModel.NewSheetCommand.Execute(null);
        var sheet = viewModel.ActiveSheet!;
        viewModel.IsGridEnabled = false;
        viewModel.IsSnapEnabled = false;

        sheet.PointerMove(new Point2(10.3, 10.3));

        Assert.Null(sheet.State.Snap);
    }

    [Fact]
    public void TogglingGridSnapOrtho_Persists()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        viewModel.IsGridEnabled = false;
        viewModel.IsSnapEnabled = false;
        viewModel.IsOrthoEnabled = true;

        var saved = new AppSettingsStore(path).Load();
        Assert.False(saved.GridEnabled);
        Assert.False(saved.SnapEnabled);
        Assert.True(saved.OrthoEnabled);
    }
}
