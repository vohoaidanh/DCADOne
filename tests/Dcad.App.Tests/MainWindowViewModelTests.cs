// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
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
    public void HidingAPane_RemovesItFromTheVisibleLayout_AndShowingItRestoresIt()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));
        Assert.True(ContainsId(viewModel.Layout, "ProjectPane"));

        viewModel.IsProjectPaneVisible = false;
        Assert.False(ContainsId(viewModel.Layout, "ProjectPane"));

        viewModel.IsProjectPaneVisible = true;
        Assert.True(ContainsId(viewModel.Layout, "ProjectPane"));
    }

    [Fact]
    public void LoadingSettings_WithAPaneHidden_StartsWithItHidden()
    {
        var path = NewTempPath();
        new AppSettingsStore(path).Save(new AppSettings { ShowMessagesPane = false });

        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        Assert.False(ContainsId(viewModel.Layout, "MessagesPane"));
    }

    [Fact]
    public void TogglingAPane_PersistsTheNewState()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        viewModel.IsCommandPaneVisible = false;

        Assert.False(new AppSettingsStore(path).Load().ShowCommandPane);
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
    public void HidingAPaneDirectlyThroughTheDockFactory_SyncsTheMenuCheckbox()
    {
        // Simulates the dock chrome's own 'X' (close/hide) button on a tool's tab, which calls the
        // factory directly and bypasses IsProjectPaneVisible entirely (M5-T2-01).
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));
        var pane = FindDockable(viewModel.Layout, "ProjectPane")!;

        pane.Factory!.HideDockable(pane);

        Assert.False(viewModel.IsProjectPaneVisible);
        Assert.False(new AppSettingsStore(path).Load().ShowProjectPane);
    }

    [Fact]
    public void RestoringAPaneDirectlyThroughTheDockFactory_SyncsTheMenuCheckbox()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));
        var pane = FindDockable(viewModel.Layout, "ProjectPane")!;
        pane.Factory!.HideDockable(pane);

        pane.Factory!.RestoreDockable(pane);

        Assert.True(viewModel.IsProjectPaneVisible);
        Assert.True(new AppSettingsStore(path).Load().ShowProjectPane);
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

        viewModel.Session.Store!.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A4LandscapeId }));

        Assert.True(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.RedoCommand.CanExecute(null));

        viewModel.UndoCommand.Execute(null);

        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.True(viewModel.RedoCommand.CanExecute(null));
    }

    private sealed class FakeNewDeviceDialogService : INewDeviceDialogService
    {
        public List<NewDeviceViewModel> Shown { get; } = [];

        public Task ShowAsync(NewDeviceViewModel viewModel)
        {
            Shown.Add(viewModel);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task NewDevice_IsDisabledUntilAProjectIsOpen_ThenOpensTheDialogOnIt()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var newDeviceDialogs = new FakeNewDeviceDialogService();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, newDeviceDialogs);
        Assert.False(viewModel.NewDeviceCommand.CanExecute(null));

        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);
        Assert.True(viewModel.NewDeviceCommand.CanExecute(null));
        await viewModel.NewDeviceCommand.ExecuteAsync(null);

        Assert.Single(newDeviceDialogs.Shown);
    }

    [Fact]
    public async Task NewDeviceAlias_OnTheCommandLine_OpensTheSameDialog()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var newDeviceDialogs = new FakeNewDeviceDialogService();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, newDeviceDialogs);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);

        viewModel.CommandLine.Invoke("ND");

        Assert.Single(newDeviceDialogs.Shown);
    }

    [Fact]
    public async Task CreatingADeviceInTheDialog_ShowsUpInTheDevicesGrid_WithALibraryPart()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var newDeviceDialogs = new FakeNewDeviceDialogService();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, newDeviceDialogs, TestParts.Catalog);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);
        await viewModel.NewDeviceCommand.ExecuteAsync(null);
        var dialog = Assert.Single(newDeviceDialogs.Shown);

        Assert.True(dialog.Picker.Select(TestParts.Relay.Id));
        dialog.CreateCommand.Execute(null);

        var row = Assert.Single(viewModel.DeviceGrid.Rows);
        Assert.Equal("K1", row.Tag);
        Assert.True(viewModel.Session.IsDirty);
        Assert.True(viewModel.Session.Store!.Current.LocalParts.ContainsKey(TestParts.Relay.Id));
    }

    private static async Task<MainWindowViewModel> WithNewProject()
    {
        var dialogs = new FakeProjectDialogService { NewProjectFolder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString()) };
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), dialogs, new FakeNewDeviceDialogService(), TestParts.Catalog);
        await viewModel.Session.NewProjectCommand.ExecuteAsync(null);
        return viewModel;
    }

    [AvaloniaFact]
    public async Task NewSheet_AddsTheSheet_OpensItsTab_AndMakesItTheActiveSheet()
    {
        var viewModel = await WithNewProject();
        Assert.Null(viewModel.ActiveSheet);

        viewModel.NewSheetCommand.Execute(null);

        var sheet = Assert.Single(viewModel.Session.Store!.Current.Sheets.Values);
        Assert.Equal(1, sheet.Number);
        Assert.Equal(sheet.Id, viewModel.ActiveSheet?.SheetId);
        Assert.True(ContainsId(viewModel.Layout, "Sheet:" + sheet.Id));
    }

    [AvaloniaFact]
    public async Task OpeningAnOpenSheetAgain_ReusesItsTab()
    {
        var viewModel = await WithNewProject();
        viewModel.NewSheetCommand.Execute(null);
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

        Assert.Null(viewModel.ActiveSheet);
        Assert.Empty(viewModel.OpenSheets);
        Assert.False(ContainsId(viewModel.Layout, "Sheet:" + sheetId));
    }

    [AvaloniaFact]
    public async Task OpeningAProjectWithSheets_OpensTheFirstSheet()
    {
        var builder = await WithNewProject();
        builder.NewSheetCommand.Execute(null);
        builder.NewSheetCommand.Execute(null);
        await builder.Session.SaveProjectCommand.ExecuteAsync(null);

        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()), new FakeProjectDialogService(), new FakeNewDeviceDialogService(), TestParts.Catalog);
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
