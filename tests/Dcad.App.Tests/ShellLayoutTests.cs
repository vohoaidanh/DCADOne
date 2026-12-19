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
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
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
        shell.Output.IsOpen = true;
        shell.Ribbon.IsCollapsed = true;
        shell.IsFullScreen = true;

        shell.Ribbon.FindItem("SH-VIEW-07")!.Command.Execute(null);

        Assert.True(shell.IsProjectPaneVisible);
        Assert.True(shell.IsPropertiesPaneVisible);
        Assert.False(shell.Output.IsOpen);
        Assert.False(shell.Ribbon.IsCollapsed);
        Assert.False(shell.IsFullScreen);
        Assert.False(shell.IsFocusMode);
    }

    [AvaloniaFact]
    public void TheViewTabsItems_AreAvailable_AndPropertiesCollapsesTheRightColumn()
    {
        var shell = WithAProject();
        Assert.All(["SH-VIEW-02", "SH-VIEW-05", "SH-VIEW-06", "SH-VIEW-07"], id => Assert.True(shell.Ribbon.FindItem(id)!.IsAvailable, id));
        Assert.Null(shell.Ribbon.FindItem("SH-VIEW-04")); // no quick tool strip (CR-10, D-65)
        Assert.True(shell.ShowsRightColumn);

        shell.Ribbon.FindItem("SH-VIEW-02")!.IsChecked = false;

        Assert.False(shell.IsPropertiesPaneVisible);
        Assert.False(shell.ShowsRightColumn);
    }

    [AvaloniaFact]
    public void TheCollapsedRightColumn_SlidesOutOverTheDrawing_AndAClickOnTheDrawingSendsItAway()
    {
        var shell = NewShell();
        shell.IsPropertiesPaneVisible = false;

        shell.SlideOutPropertiesCommand.Execute(null);
        Assert.True(shell.IsRightColumnSlidOut);
        Assert.True(shell.ShowsRightColumn);
        Assert.Equal((1, 2), (shell.RightColumnStart, shell.RightColumnSpan)); // over the documents' column too

        shell.HideSlidOutColumns();
        Assert.False(shell.ShowsRightColumn);

        shell.SlideOutPropertiesCommand.Execute(null);
        shell.PinRightColumnCommand.Execute(null);
        Assert.True(shell.IsPropertiesPaneVisible);
        Assert.False(shell.IsRightColumnSlidOut);
        Assert.Equal((2, 1), (shell.RightColumnStart, shell.RightColumnSpan));
    }

    [AvaloniaFact]
    public void FocusMode_HidesBothColumns_AndRestoresThem()
    {
        var shell = NewShell();

        shell.ToggleFocusModeCommand.Execute(null);
        Assert.False(shell.IsProjectPaneVisible || shell.IsPropertiesPaneVisible);

        shell.ToggleFocusModeCommand.Execute(null);
        Assert.True(shell.IsProjectPaneVisible && shell.IsPropertiesPaneVisible);
    }

    [AvaloniaFact]
    public void CtrlE_DocksTheRightColumn_WithTheSelectionsProperties()
    {
        var shell = NewShell();
        shell.IsPropertiesPaneVisible = false;
        shell.ShowHistoryTabCommand.Execute(null);

        shell.ShowPropertiesCommand.Execute(null);

        Assert.True(shell.IsPropertiesPaneVisible);
        Assert.True(shell.ShowsPropsTab);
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
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = page1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = page2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        new Dcad.IO.Project.ProjectStorage().Save(folder, store.Current);
        return (folder, page1, page2);
    }

    [AvaloniaFact]
    public void TheLayout_IsKeptAcrossRestarts()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var first = new MainWindowViewModel(settings);
        first.Ribbon.IsCollapsed = true;
        first.IsPropertiesPaneVisible = false;
        first.LeftColumnWidth = 420;
        first.RightColumnWidth = 360;
        first.SelectNavTabAtCommand.Execute("2");
        first.SaveLayout();
        first.SaveOnClose(new DialogBounds(40, 50, 1200, 800), maximized: true);

        var second = new MainWindowViewModel(settings);

        Assert.True(second.Ribbon.IsCollapsed);
        Assert.False(second.IsPropertiesPaneVisible);
        Assert.Equal(420, second.LeftColumnWidth);
        Assert.Equal(360, second.RightColumnWidth);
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
    public void ResetLayout_AlsoResetsTheColumnWidths()
    {
        var shell = NewShell();
        shell.LeftColumnWidth = 450;
        shell.RightColumnWidth = 450;

        shell.ResetLayoutCommand.Execute(null);

        Assert.Equal(AppSettings.DefaultLeftColumnWidth, shell.LeftColumnWidth);
        Assert.Equal(AppSettings.DefaultRightColumnWidth, shell.RightColumnWidth);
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
    public void ASettingsFileThatCannotBeWritten_DoesNotFailTheAction()
    {
        var path = NewSettingsPath();
        Directory.CreateDirectory(path); // a folder where the file goes: the final rename fails
        var (folder, _, _) = SavedProject();
        var shell = new MainWindowViewModel(new AppSettingsStore(path));

        shell.IsPropertiesPaneVisible = false;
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
        shell.Selection.Select(Dcad.App.Selection.SelectionSet.Of(sheet: sheet.Id), origin: null);
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.ToggleRightColumnCommand.Execute(null);
            shell.SlideOutPropertiesCommand.Execute(null);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var title = window.GetVisualDescendants().OfType<PropertiesPaneView>().Single()
                .GetVisualDescendants().OfType<TextBox>().First(t => t.IsEffectivelyVisible && t.DataContext is PropertyFieldViewModel { Label: var label } && label == Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetTitle);
            Assert.True(title.Focus());
            title.Text = "Lights";

            window.MouseDown(new Avalonia.Point(900, 400), Avalonia.Input.MouseButton.Left);
            window.MouseUp(new Avalonia.Point(900, 400), Avalonia.Input.MouseButton.Left);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.False(shell.IsRightColumnSlidOut);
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

    [AvaloniaFact]
    public void TheClickThatDismissesTheColumn_DoesNotReachTheRunningTool()
    {
        var shell = WithAProject();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var pressed = 0;
            var canvas = window.GetVisualDescendants().OfType<Dcad.Canvas.Avalonia.CadCanvasControl>().First();
            canvas.CadPointerPressed += (_, _) => pressed++;
            canvas.CadPointerReleased += (_, _) => pressed++;
            var point = canvas.TranslatePoint(new Avalonia.Point(canvas.Bounds.Width - 40, canvas.Bounds.Height / 2), window)!.Value;
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            window.MouseDown(point, Avalonia.Input.MouseButton.Left);
            window.MouseUp(point, Avalonia.Input.MouseButton.Left);
            Assert.False(shell.IsLeftColumnSlidOut);
            Assert.Equal(0, pressed);

            window.MouseDown(point, Avalonia.Input.MouseButton.Left); // the next click is the drawing's again
            window.MouseUp(point, Avalonia.Input.MouseButton.Left);
            Assert.Equal(2, pressed);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Output_ThatOpenedByItself_CollapsesOnADrawingClick_UnlessPinnedOrOpenedByTheUser()
    {
        var shell = NewShell();
        var output = shell.Output;

        output.Show(OutputViewModel.DrcTabId);
        output.CollapseIfOpenedByItself();
        Assert.False(output.IsOpen);

        output.Show(OutputViewModel.DrcTabId);
        output.IsPinned = true;
        output.CollapseIfOpenedByItself();
        Assert.True(output.IsOpen); // pinned
        output.IsPinned = false;
        output.ToggleOpenCommand.Execute(null);

        output.ToggleOpenCommand.Execute(null); // Ctrl+J: the user's
        output.CollapseIfOpenedByItself();
        Assert.True(output.IsOpen);
        output.Show(OutputViewModel.DrcTabId); // already open by the user: it stays theirs
        output.CollapseIfOpenedByItself();
        Assert.True(output.IsOpen);
    }

    [AvaloniaFact]
    public void TheOutputPin_IsKeptAcrossRestarts()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var first = new MainWindowViewModel(settings);

        first.Output.IsPinned = true;

        Assert.True(new MainWindowViewModel(settings).Output.IsPinned);
    }

    [AvaloniaFact]
    public void TheDrcField_CountsTheIssues_AndOpensTheDrcTabForGood()
    {
        var shell = WithAProject();
        Assert.Equal("DRC", shell.Drc.BadgeText);
        Assert.False(shell.Drc.HasIssues);

        shell.Drc.Issues.Add(new DrcIssueItem(new Dcad.Sdk.Drc.DrcIssue("TEST", Dcad.Sdk.Drc.DrcSeverity.Warning, "test.key", "a warning")));
        Assert.Equal("⚠ DRC 1", shell.Drc.BadgeText);
        Assert.True(shell.Drc.HasIssues);

        shell.ShowDrcTabCommand.Execute(null);
        Assert.True(shell.Output.IsOpen);
        Assert.Equal(OutputViewModel.DrcTabId, shell.Output.SelectedTab.Id);
        shell.Output.CollapseIfOpenedByItself();
        Assert.True(shell.Output.IsOpen);
    }

    [AvaloniaFact]
    public void ThePagesCursorPosition_ReachesTheStatusBar_AndIsFormattedAlike()
    {
        var shell = NewShell();
        Assert.Null(shell.CursorStatus);

        shell.Host.SetCursorStatus(Dcad.Modules.Schematic.Pages.PageDocumentKind.CursorText(new Dcad.Core.Point2(125, 80.54)));
        Assert.Equal("X 125.0 Y 80.5 mm", shell.CursorStatus);

        shell.Host.SetCursorStatus(null);
        Assert.Null(shell.CursorStatus);
    }

    /// <summary>A release that never comes (capture lost, the window left) must not eat the next click's release, or the
    /// running tool would stay in the middle of a drag.</summary>
    [AvaloniaFact]
    public void TheDismissingClick_WhoseReleaseWasLost_DoesNotSwallowTheNextRelease()
    {
        var shell = WithAProject();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var pressed = 0;
            var released = 0;
            var canvas = window.GetVisualDescendants().OfType<Dcad.Canvas.Avalonia.CadCanvasControl>().First();
            canvas.CadPointerPressed += (_, _) => pressed++;
            canvas.CadPointerReleased += (_, _) => released++;
            var point = canvas.TranslatePoint(new Avalonia.Point(canvas.Bounds.Width - 40, canvas.Bounds.Height / 2), window)!.Value;
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            window.MouseDown(point, MouseButton.Left); // its release never arrives

            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, pressed);
            Assert.Equal(1, released);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Only the drawing loses the dismissing click: a document tab still activates, and a click there is no
    /// "drawing click" for an Output panel that opened by itself.</summary>
    [AvaloniaFact]
    public void AClickOnADocumentTab_IsNotADrawingClick()
    {
        var shell = WithAProject();
        var store = shell.Session.Store!;
        foreach (var number in Enumerable.Range(2, 5)) // enough tabs for one to lie beyond the slid-out column
        {
            var sheet = new Sheet { Id = SheetId.New(), Number = number, PlotFrameId = PlotFrameDefaults.A3LandscapeId };
            Assert.True(store.Execute(new AddSheet(sheet)).Succeeded);
            shell.OpenSheet(sheet.Id);
        }

        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            shell.ToggleLeftColumnCommand.Execute(null);
            shell.ShowNavTabCommand.Execute(shell.NavTabs[0]);
            shell.Output.Show(OutputViewModel.DrcTabId);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            var documents = Documents(shell);
            var point = default(Avalonia.Point);
            var other = window.GetVisualDescendants().OfType<Dock.Avalonia.Controls.DocumentTabStripItem>().First(t =>
            {
                point = t.TranslatePoint(new Avalonia.Point(t.Bounds.Width / 2, t.Bounds.Height / 2), window)!.Value;
                return !ReferenceEquals(t.DataContext, documents.ActiveDockable) && point.X > shell.LeftColumnWidth + 30;
            });
            var target = other.DataContext;

            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.False(shell.IsLeftColumnSlidOut);
            Assert.Same(target, documents.ActiveDockable);

            var back = window.GetVisualDescendants().OfType<Dock.Avalonia.Controls.DocumentTabStripItem>()
                .First(t => !ReferenceEquals(t.DataContext, documents.ActiveDockable));
            var backPoint = back.TranslatePoint(new Avalonia.Point(back.Bounds.Width / 2, back.Bounds.Height / 2), window)!.Value;
            window.MouseDown(backPoint, MouseButton.Left);
            window.MouseUp(backPoint, MouseButton.Left);

            Assert.True(shell.Output.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AClickOnTheDrawing_CollapsesAnOutputThatOpenedByItself()
    {
        var shell = WithAProject();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var canvas = window.GetVisualDescendants().OfType<Dcad.Canvas.Avalonia.CadCanvasControl>().First();
            var point = canvas.TranslatePoint(new Avalonia.Point(canvas.Bounds.Width / 2, 10), window)!.Value;
            shell.Output.Show(OutputViewModel.DrcTabId);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);

            Assert.False(shell.Output.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Output_OpenedFromTheRibbon_AfterItCollapsedByItself_IsTheUsers()
    {
        var shell = NewShell();
        var toggle = shell.Ribbon.FindItem("SH-VIEW-03")!;

        shell.Output.Show(OutputViewModel.DrcTabId);
        shell.Output.CollapseIfOpenedByItself();
        toggle.Command.Execute(null);
        shell.Output.CollapseIfOpenedByItself();

        Assert.True(shell.Output.IsOpen);
    }

    [AvaloniaFact]
    public void TheRibbonsOutputToggle_FollowsThePanel()
    {
        var shell = NewShell();
        var toggle = shell.Ribbon.FindItem("SH-VIEW-03")!;
        var changes = 0;
        toggle.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(toggle.IsChecked) ? 1 : 0;

        shell.Output.Show(OutputViewModel.DrcTabId);
        Assert.Equal(1, changes);
        Assert.True(toggle.IsChecked);

        shell.Output.CollapseIfOpenedByItself();
        Assert.Equal(2, changes);
        Assert.False(toggle.IsChecked);
    }

    /// <summary>D-06: a panel that opened by itself is a moment's state: the next session starts collapsed. A pinned one
    /// is meant to stay.</summary>
    [AvaloniaFact]
    public void Output_ThatOpenedByItself_IsNotSavedAsOpen_UnlessPinned()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);

        shell.Output.Show(OutputViewModel.DrcTabId);
        Assert.False(settings.Load().OutputOpen);

        shell.Output.IsPinned = true;
        Assert.True(settings.Load().OutputOpen);
    }

    [AvaloniaFact]
    public void ResetLayout_DropsTheOutputPin()
    {
        var shell = NewShell();
        shell.Output.IsPinned = true;

        shell.Ribbon.FindItem("SH-VIEW-07")!.Command.Execute(null);

        Assert.False(shell.Output.IsPinned);
    }

    [AvaloniaFact]
    public void TheDrcField_TurnsOrangeWithIssues()
    {
        var shell = WithAProject();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var field = window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("drc"));
            Assert.True(window.TryFindResource("ShWarnBrush", window.ActualThemeVariant, out var warn));
            Assert.NotEqual(warn, field.Foreground);

            shell.Drc.Issues.Add(new DrcIssueItem(new Dcad.Sdk.Drc.DrcIssue("TEST", Dcad.Sdk.Drc.DrcSeverity.Warning, "test.key", "a warning")));
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.Equal(warn, field.Foreground);
        }
        finally
        {
            window.Close();
        }
    }

    [Theory]
    [InlineData(-0.04, 0, "X 0.0 Y 0.0 mm")]
    [InlineData(-0.06, 10, "X -0.1 Y 10.0 mm")]
    public void TheCursorText_NeverShowsMinusZero(double x, double y, string expected) =>
        Assert.Equal(expected, Dcad.Modules.Schematic.Pages.PageDocumentKind.CursorText(new Point2(x, y)));

    [AvaloniaFact]
    public void APage_KeepsItsView_WhenItsTabClosesAndOpens()
    {
        var shell = WithAProject();
        var pages = Dcad.Modules.Schematic.Pages.SchematicPages.For(shell.Host);
        var sheet = shell.Session.Store!.Current.Sheets.Keys.Single();
        var editor = pages.Open(sheet)!;
        editor.ViewState = "11 22 3";

        shell.Host.CloseView(Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId, sheet.Value.ToString());
        var reopened = pages.Open(sheet)!;

        Assert.NotSame(editor, reopened);
        Assert.Equal("11 22 3 2.5", reopened.ViewState);
    }

    [AvaloniaFact]
    public void ANoteOfAnotherProjectsView_DoesNotReachThisOne()
    {
        var shell = WithAProject();
        var pages = Dcad.Modules.Schematic.Pages.SchematicPages.For(shell.Host);
        var sheet = shell.Session.Store!.Current.Sheets.Keys.Single();
        pages.Open(sheet)!.ViewState = "11 22 3";
        shell.Host.CloseView(Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId, sheet.Value.ToString());

        var document = shell.Session.Store!.Current; // the same sheet ids, in a store of its own
        shell.Session.Store = new DocumentStore(document, new CommandContext(TestParts.Catalog));

        Assert.NotEqual("11 22 3", pages.Open(sheet)!.ViewState);
    }

    [AvaloniaFact]
    public void APagesView_IsRemembered_WhenAnotherProjectOpens()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var (folder, _, page2) = SavedProject();
        var (other, _, _) = SavedProject();
        var pageKey = Dcad.Modules.Schematic.Pages.SchematicPages.KeyOf(page2);
        var shell = new MainWindowViewModel(settings);
        shell.Session.OpenRecentCommand.Execute(folder);
        shell.OpenView(Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId, pageKey);
        Dcad.Modules.Schematic.Pages.SchematicPages.For(shell.Host).Open(page2)!.ViewState = "11 22 3";

        shell.Session.OpenRecentCommand.Execute(other);

        Assert.Equal("11 22 3 2.5", settings.Load().ProjectTabs[folder].Documents.Single(d => d.Key == pageKey).View);
    }

    [AvaloniaFact]
    public void TheGridCombo_SetsTheActivePagesStep_AndTheStatusBarFollows()
    {
        var shell = WithAProject();
        var pages = Dcad.Modules.Schematic.Pages.SchematicPages.For(shell.Host);
        var page = pages.Open(shell.Session.Store!.Current.Sheets.Keys.Single())!;
        var combo = new Dcad.Modules.Schematic.Ribbon.SchematicRibbon().Choices("SR-HOME-20", shell.Host)!;
        var changes = 0;
        combo.Changed += (_, _) => changes++;
        Assert.Equal("2.5 mm", combo.Current);
        Assert.Equal(["1 mm", "2.5 mm", "5 mm", "10 mm"], combo.Options);

        combo.Choose("5 mm");

        Assert.Equal(5, page.GridStepMm);
        Assert.Equal("5 mm", combo.Current);
        Assert.Equal(1, changes);
        Assert.Contains("5 mm", shell.GridStatus, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void HidingTheGrid_ReachesThePages_AndIsSaved()
    {
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));
        var shell = new MainWindowViewModel(settings);
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        shell.Session.Store = store;
        var page = Dcad.Modules.Schematic.Pages.SchematicPages.For(shell.Host).Open(store.Current.Sheets.Keys.Single())!;

        shell.IsGridVisible = false;

        Assert.False(page.ShowGrid);
        Assert.False(settings.Load().ShowGrid);
    }

    [AvaloniaFact]
    public void TheSnapField_ShowsWhatTheHostSays()
    {
        var shell = NewShell();

        shell.Host.SetSnapStatus("⌖ pin K1.X1.30");
        Assert.Equal("⌖ pin K1.X1.30", shell.SnapStatus);

        shell.Host.SetSnapStatus(null);
        Assert.Null(shell.SnapStatus);
    }

    [AvaloniaFact]
    public void TheZoomField_FollowsTheActivePage_AndGoesWithIt()
    {
        var shell = WithAProject();
        var pages = Dcad.Modules.Schematic.Pages.SchematicPages.For(shell.Host);
        var page = pages.Open(shell.Session.Store!.Current.Sheets.Keys.Single())!;

        page.ZoomToFullSize();
        Assert.Equal("100 %", shell.ZoomStatus);

        page.ViewState = "0 0 " + (Dcad.Canvas.Viewport.FullSizeZoom * 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("200 %", shell.ZoomStatus);

        shell.OpenViewFromMenuCommand.Execute(Dcad.Modules.Schematic.Devices.DevicesDocumentKind.KindId);
        Assert.Null(shell.ZoomStatus);
    }
}
