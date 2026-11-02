// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>U2 gate, slice g1a: Ctrl+1/2/3, Ctrl+Tab, Ctrl+F4 (SH-08, SH-10), focus mode, full screen, Reset layout and
/// the Quick tools toggle (SH-18, SH-VIEW-04…07).</summary>
public sealed class ShellLayoutTests
{
    private static MainWindowViewModel NewShell() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));

    /// <summary>A project with one page: Welcome closed, Devices and page 1 open.</summary>
    private static MainWindowViewModel WithAProject()
    {
        var shell = NewShell();
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        shell.Session.Store = store;
        return shell;
    }

    private static IDock Documents(MainWindowViewModel shell) => Find(shell.Layout).OfType<IDock>().Single(d => d.Id == "Documents");

    private static IEnumerable<IDockable> Find(IDockable dockable)
    {
        yield return dockable;
        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children.SelectMany(Find))
            {
                yield return child;
            }
        }
    }

    [AvaloniaFact]
    public void FocusMode_HidesTheChrome_AndRestoresWhatWasThere()
    {
        var shell = NewShell();
        shell.Output.IsOpen = true;

        shell.ToggleFocusModeCommand.Execute(null);
        Assert.True(shell.Ribbon.IsCollapsed);
        Assert.False(shell.IsProjectPaneVisible);
        Assert.False(shell.Output.IsOpen);

        shell.ToggleFocusModeCommand.Execute(null);
        Assert.False(shell.Ribbon.IsCollapsed);
        Assert.True(shell.IsProjectPaneVisible);
        Assert.True(shell.Output.IsOpen);
    }

    [AvaloniaFact]
    public void FocusMode_IsNotStored_TheSettingsKeepTheLayoutItRestores()
    {
        var store = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));
        var shell = new MainWindowViewModel(store);
        shell.Output.IsOpen = true;

        shell.ToggleFocusModeCommand.Execute(null);

        var saved = store.Load();
        Assert.True(saved.ShowProjectPane);
        Assert.True(saved.OutputOpen);
    }

    [AvaloniaFact]
    public void ResetLayout_RestoresTheDefaultRegions()
    {
        var shell = NewShell();
        shell.IsProjectPaneVisible = false;
        shell.IsPropertiesPaneVisible = false;
        shell.IsToolStripVisible = false;
        shell.Output.IsOpen = true;
        shell.Ribbon.IsCollapsed = true;
        shell.IsFullScreen = true;

        shell.Ribbon.FindItem("SH-VIEW-07")!.Command.Execute(null);

        Assert.True(shell.IsProjectPaneVisible);
        Assert.True(shell.IsPropertiesPaneVisible);
        Assert.True(shell.IsToolStripVisible);
        Assert.False(shell.Output.IsOpen);
        Assert.False(shell.Ribbon.IsCollapsed);
        Assert.False(shell.IsFullScreen);
        Assert.False(shell.IsFocusMode);
    }

    [AvaloniaFact]
    public void TheViewTabsWindowItems_AreAvailable_AndQuickToolsHidesTheStrip()
    {
        var shell = WithAProject();
        Assert.All(["SH-VIEW-04", "SH-VIEW-05", "SH-VIEW-06", "SH-VIEW-07"], id => Assert.True(shell.Ribbon.FindItem(id)!.IsAvailable, id));
        Assert.True(shell.ShowsToolStrip); // a page has quick tools

        shell.Ribbon.FindItem("SH-VIEW-04")!.IsChecked = false;

        Assert.False(shell.ShowsToolStrip);
        Assert.True(shell.HasToolStrip);
    }

    [AvaloniaFact]
    public void CtrlNumber_SelectsTheLeftColumnsTab_AndShowsTheColumn()
    {
        var shell = NewShell();
        shell.IsProjectPaneVisible = false;

        shell.SelectNavTabAtCommand.Execute("2");

        Assert.Same(shell.NavTabs[1], shell.SelectedNavTab);
        Assert.True(shell.IsProjectPaneVisible);
        shell.SelectNavTabAtCommand.Execute("9"); // no ninth tab: nothing happens
        Assert.Same(shell.NavTabs[1], shell.SelectedNavTab);
    }

    [AvaloniaFact]
    public void CtrlTab_CyclesTheDocumentTabs_AndCtrlF4_ClosesTheOneInFront()
    {
        var shell = WithAProject();
        var documents = Documents(shell);
        var tabs = documents.VisibleDockables!.ToList();
        Assert.True(tabs.Count >= 2);
        var start = documents.ActiveDockable!;
        var index = tabs.IndexOf(start);

        shell.CycleDocument(+1);
        Assert.Same(tabs[(index + 1) % tabs.Count], documents.ActiveDockable);
        shell.CycleDocument(-1);
        Assert.Same(start, documents.ActiveDockable);

        shell.CloseFrontDocumentCommand.Execute(null);
        Assert.DoesNotContain(start, documents.VisibleDockables!);
    }

    [AvaloniaFact]
    public void F11_PutsTheWindowInFullScreen_AndBackToWhereItWas()
    {
        var shell = NewShell();
        var window = new MainWindow { DataContext = shell };
        try
        {
            window.Show();
            window.WindowState = WindowState.Maximized;

            shell.ToggleFullScreenCommand.Execute(null);
            Assert.Equal(WindowState.FullScreen, window.WindowState);

            shell.ToggleFullScreenCommand.Execute(null);
            Assert.Equal(WindowState.Maximized, window.WindowState);

            shell.IsFullScreen = true;
            window.WindowState = WindowState.Minimized; // minimized is not leaving full screen
            Assert.True(shell.IsFullScreen);
            window.WindowState = WindowState.Normal; // left full screen another way
            Assert.False(shell.IsFullScreen);

            window.WindowState = WindowState.FullScreen; // entered full screen another way
            Assert.True(shell.IsFullScreen);
            shell.ToggleFullScreenCommand.Execute(null);
            Assert.Equal(WindowState.Normal, window.WindowState);
        }
        finally
        {
            window.Close();
        }
    }

    private static string NewSettingsPath() => Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json");

    /// <summary>A saved project with two pages, in its own folder.</summary>
    private static (string Folder, SheetId Page1, SheetId Page2) SavedProject()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "layout.dcad");
        var (page1, page2) = (SheetId.New(), SheetId.New());
        var store = new DocumentStore(ProjectDocument.Create("Layout", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = page1, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = page2, Number = 2, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        new Dcad.IO.Project.ProjectStorage().Save(folder, store.Current);
        return (folder, page1, page2);
    }

    [AvaloniaFact]
    public void TheLayout_IsKeptAcrossRestarts()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var first = new MainWindowViewModel(settings);
        first.Ribbon.IsCollapsed = true;
        first.IsToolStripVisible = false;
        first.LeftColumnWidth = 420;
        first.NavigationShare = 0.3;
        first.SelectNavTabAtCommand.Execute("2");
        first.SaveLayout();
        first.SaveOnClose(new DialogBounds(40, 50, 1200, 800), maximized: true);

        var second = new MainWindowViewModel(settings);

        Assert.True(second.Ribbon.IsCollapsed);
        Assert.False(second.IsToolStripVisible);
        Assert.Equal(420, second.LeftColumnWidth);
        Assert.Equal(0.3, second.NavigationShare);
        Assert.Same(second.NavTabs[1], second.SelectedNavTab);
        Assert.Equal((new DialogBounds(40, 50, 1200, 800), true), second.WindowPlacement);
    }

    [AvaloniaFact]
    public void FocusMode_DoesNotSaveTheCollapsedRibbon()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);

        shell.ToggleFocusModeCommand.Execute(null);

        Assert.False(settings.Load().RibbonCollapsed);
    }

    [AvaloniaFact]
    public void ResetLayout_AlsoResetsTheColumnWidthAndSplit()
    {
        var shell = NewShell();
        shell.LeftColumnWidth = 500;
        shell.NavigationShare = 0.2;

        shell.ResetLayoutCommand.Execute(null);

        Assert.Equal(AppSettings.DefaultLeftColumnWidth, shell.LeftColumnWidth);
        Assert.Equal(0.6, shell.NavigationShare); // the Schematic workspace's share
    }

    [AvaloniaFact]
    public void AProjectsTabs_OpenAgain_WithTheOneInFront()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var (folder, _, page2) = SavedProject();
        var first = new MainWindowViewModel(settings);
        first.Session.OpenRecentCommand.Execute(folder);
        first.OpenView(Dcad.Modules.Schematic.Wires.WiresDocumentKind.KindId);
        first.OpenView(Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId, Dcad.Modules.Schematic.Pages.SchematicPages.KeyOf(page2));
        first.SaveOnClose(null, maximized: false);

        var second = new MainWindowViewModel(settings);
        second.Session.OpenRecentCommand.Execute(folder);

        var titles = Documents(second).VisibleDockables!.Select(d => d.Id).ToList();
        Assert.Contains(titles, id => id.EndsWith(Dcad.Modules.Schematic.Wires.WiresDocumentKind.KindId, StringComparison.Ordinal));
        Assert.Equal(new Dcad.Sdk.Ui.DocumentRef(Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId, Dcad.Modules.Schematic.Pages.SchematicPages.KeyOf(page2)), second.Host.ActiveDocument);
    }

    [AvaloniaFact]
    public void ATabWhoseItemIsGone_IsNotOpenedAgain()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var (folder, _, _) = SavedProject();
        var gone = Dcad.Modules.Schematic.Pages.SchematicPages.KeyOf(SheetId.New());
        settings.Save(settings.Load() with
        {
            RecentProjects = [folder],
            ProjectTabs = new Dictionary<string, ProjectTabSet>
            {
                [folder] = new([new OpenDocument("schematic.page", gone), new OpenDocument("no.such.kind", null)], null),
            },
        });

        var shell = new MainWindowViewModel(settings);
        shell.Session.OpenRecentCommand.Execute(folder);

        Assert.DoesNotContain(Documents(shell).VisibleDockables!, d => d.Id.Contains("no.such.kind", StringComparison.Ordinal));
        Assert.DoesNotContain(Documents(shell).VisibleDockables!, d => d.Id.EndsWith(gone, StringComparison.Ordinal));
        Assert.Contains(Documents(shell).VisibleDockables!, d => d.Id.Contains("schematic.page", StringComparison.Ordinal)); // the first page opened
    }

    [AvaloniaFact]
    public void AProjectsTabs_ComeBackInTheirOrder_AndClosedOnesStayClosed()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var (folder, _, page2) = SavedProject();
        var pageKind = Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId;
        var wiresKind = Dcad.Modules.Schematic.Wires.WiresDocumentKind.KindId;
        var page2Key = Dcad.Modules.Schematic.Pages.SchematicPages.KeyOf(page2);
        settings.Save(settings.Load() with
        {
            RecentProjects = [folder],
            ProjectTabs = new Dictionary<string, ProjectTabSet>
            {
                [folder] = new([new OpenDocument(wiresKind, null), new OpenDocument(pageKind, page2Key)], new OpenDocument(wiresKind, null)),
            },
        });

        var shell = new MainWindowViewModel(settings);
        shell.Session.OpenRecentCommand.Execute(folder);

        var tabs = Documents(shell).VisibleDockables!.Select(d => d.Id).ToList();
        Assert.Equal(2, tabs.Count); // not the first page or the Devices tab that open by default
        Assert.EndsWith(wiresKind, tabs[0], StringComparison.Ordinal);
        Assert.EndsWith(page2Key, tabs[1], StringComparison.Ordinal);
        Assert.Equal(new Dcad.Sdk.Ui.DocumentRef(wiresKind, null), shell.Host.ActiveDocument);
    }

    [AvaloniaFact]
    public void TheDefaultSplit_IsNotStoredAsTheUsersOwn()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);

        shell.SaveLayout();

        Assert.Null(settings.Load().NavigationShare);
    }

    [AvaloniaFact]
    public void ASettingsFileThatCannotBeWritten_DoesNotFailTheAction()
    {
        var path = NewSettingsPath();
        Directory.CreateDirectory(path); // a folder where the file goes: the final rename fails
        var (folder, _, _) = SavedProject();
        var shell = new MainWindowViewModel(new AppSettingsStore(path));

        shell.IsToolStripVisible = false;
        shell.Session.OpenRecentCommand.Execute(folder);
        shell.SaveOnClose(null, maximized: false);

        Assert.Equal(folder, shell.Session.ProjectFolder);
    }

    [AvaloniaFact]
    public void AWindowClosedFullScreen_ReopensMaximized_IfItWasBefore()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        window.WindowState = WindowState.Maximized;
        shell.IsFullScreen = true;

        window.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(settings.Load().MainWindowMaximized);
    }

    [Fact]
    public void ProjectTabKeysThatDifferOnlyByCase_DoNotCostTheOtherSettings()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        Directory.CreateDirectory(Path.GetDirectoryName(settings.FilePath)!);
        File.WriteAllText(settings.FilePath, "{ \"Language\": \"vi\", \"ProjectTabs\": { \"P\": { \"Documents\": [] }, \"p\": { \"Documents\": [] } } }");

        var loaded = settings.Load();

        Assert.Equal("vi", loaded.Language);
        Assert.Single(loaded.ProjectTabs);
    }

    [AvaloniaFact]
    public void TheCollapsedColumn_SlidesOut_FromItsStrip_AndCtrlBSendsItAway()
    {
        var shell = NewShell();
        shell.ToggleLeftColumnCommand.Execute(null);
        Assert.False(shell.ShowsLeftColumn);

        shell.ShowNavTabCommand.Execute(shell.NavTabs[1]);

        Assert.True(shell.IsLeftColumnSlidOut);
        Assert.True(shell.ShowsLeftColumn);
        Assert.False(shell.IsProjectPaneVisible); // over the drawing: the column stays collapsed
        Assert.Equal(2, shell.LeftColumnSpan);
        Assert.Same(shell.NavTabs[1], shell.SelectedNavTab);

        shell.ShowNavTabCommand.Execute(shell.NavTabs[0]); // another tab, in the slid-out column
        Assert.True(shell.IsLeftColumnSlidOut);

        shell.ToggleLeftColumnCommand.Execute(null);
        Assert.False(shell.ShowsLeftColumn);
        Assert.Equal(1, shell.LeftColumnSpan);
    }

    [AvaloniaFact]
    public void ATabOfTheDockedColumn_DoesNotSlideOut()
    {
        var shell = NewShell();

        shell.ShowNavTabCommand.Execute(shell.NavTabs[1]);

        Assert.False(shell.IsLeftColumnSlidOut);
        Assert.True(shell.IsProjectPaneVisible);
    }

    [AvaloniaFact]
    public void Pinning_DocksTheColumn_AndThatIsSaved_WhileSlidingOutIsNot()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);
        shell.ToggleLeftColumnCommand.Execute(null);

        shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
        Assert.False(settings.Load().ShowProjectPane);

        shell.PinLeftColumnCommand.Execute(null);

        Assert.True(shell.IsProjectPaneVisible);
        Assert.False(shell.IsLeftColumnSlidOut);
        Assert.True(settings.Load().ShowProjectPane);
    }

    [AvaloniaFact]
    public void FocusMode_SendsASlidOutColumnAway()
    {
        var shell = NewShell();
        shell.ToggleLeftColumnCommand.Execute(null);
        shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);

        shell.ToggleFocusModeCommand.Execute(null);

        Assert.False(shell.ShowsLeftColumn);
    }

    [AvaloniaFact]
    public void InTheWindow_ClickingTheDrawing_SendsTheSlidOutColumnAway_ButClickingTheColumnDoesNot()
    {
        var shell = NewShell();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            window.MouseDown(new Avalonia.Point(100, 400), Avalonia.Input.MouseButton.Left); // on the slid-out column
            window.MouseUp(new Avalonia.Point(100, 400), Avalonia.Input.MouseButton.Left);
            Assert.True(shell.IsLeftColumnSlidOut);

            window.MouseDown(new Avalonia.Point(900, 400), Avalonia.Input.MouseButton.Left); // beside it, on the drawing
            window.MouseUp(new Avalonia.Point(900, 400), Avalonia.Input.MouseButton.Left);
            Assert.False(shell.IsLeftColumnSlidOut);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AnEditInTheSlidOutColumn_IsKept_WhenClickingTheDrawingSendsItAway()
    {
        var shell = WithAProject();
        var sheet = shell.Session.Store!.Current.Sheets.Values.Single();
        shell.Selection.Select(new Dcad.App.Selection.SelectionSet { Sheet = sheet.Id }, origin: null);
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var title = window.GetVisualDescendants().OfType<PropertiesPaneView>().Single()
                .GetVisualDescendants().OfType<TextBox>().First(t => t.IsEffectivelyVisible && !t.IsReadOnly);
            Assert.True(title.Focus());
            title.Text = "Lights";

            window.MouseDown(new Avalonia.Point(900, 400), Avalonia.Input.MouseButton.Left);
            window.MouseUp(new Avalonia.Point(900, 400), Avalonia.Input.MouseButton.Left);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.False(shell.IsLeftColumnSlidOut);
            Assert.Equal("Lights", shell.Session.Store.Current.Sheets[sheet.Id].Title);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LeavingFocusMode_SendsAColumnSlidOutDuringIt_Away()
    {
        var shell = NewShell();
        shell.ToggleLeftColumnCommand.Execute(null); // collapsed before focus mode: leaving it changes nothing else
        shell.ToggleFocusModeCommand.Execute(null);
        shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);

        shell.ToggleFocusModeCommand.Execute(null);

        Assert.False(shell.ShowsLeftColumn);
    }

    [AvaloniaFact]
    public void Pinning_InFocusMode_Stays_AfterLeavingIt_AndIsSaved()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);
        shell.ToggleLeftColumnCommand.Execute(null);
        shell.ToggleFocusModeCommand.Execute(null);
        shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);

        shell.PinLeftColumnCommand.Execute(null);
        Assert.True(settings.Load().ShowProjectPane);

        shell.ToggleFocusModeCommand.Execute(null);
        Assert.True(shell.IsProjectPaneVisible);
        Assert.True(settings.Load().ShowProjectPane);
    }

    [AvaloniaFact]
    public void CtrlB_OnASlidOutColumn_GivesTheFocusBackToTheCanvas()
    {
        var shell = WithAProject();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var canvas = window.GetVisualDescendants().OfType<Dcad.Canvas.Avalonia.CadCanvasControl>().First();
            Assert.True(canvas.Focus());
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var inTheColumn = window.GetVisualDescendants().OfType<Button>().First(b => b.Command == shell.PinLeftColumnCommand);
            Assert.True(inTheColumn.Focus()); // as a click on the column does

            shell.ToggleLeftColumnCommand.Execute(null);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.True(canvas.IsFocused); // typed letters reach the command input (SH-14)
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AToast_ShowsOverTheSlidOutColumn()
    {
        var shell = NewShell();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            shell.Toast.ShowSuccess("Saved");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var text = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Saved");
            var at = text.TranslatePoint(new Avalonia.Point(2, text.Bounds.Height / 2), window)!.Value;

            var hit = window.InputHitTest(at) as Avalonia.Visual;

            Assert.DoesNotContain(window.FindControl<Grid>("LeftColumnGrid")!, hit!.GetSelfAndVisualAncestors());
        }
        finally
        {
            window.Close();
        }
    }
}
