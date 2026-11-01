// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
}
