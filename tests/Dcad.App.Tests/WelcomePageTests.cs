// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>docs/ui SH-19: the Welcome page is shown with no project, closes when one opens, comes back when it
/// closes, and Help ▸ Welcome page reopens it.</summary>
public sealed class WelcomePageTests
{
    private static string NewSettingsPath() => Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json");

    private static MainWindowViewModel NewShell(AppSettingsStore? settings = null) => new(settings ?? new AppSettingsStore(NewSettingsPath()));

    private static DocumentStore NewStore() =>
        new(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));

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

    private static int WelcomeTabs(MainWindowViewModel shell) => Dockables(shell.Layout).Count(d => d.Id == "Welcome");

    [AvaloniaFact]
    public void AtStart_TheWelcomePageIsTheActiveTab_AndNoDocumentIsActive()
    {
        var shell = NewShell();

        Assert.True(shell.IsWelcomePageOpen);
        Assert.Equal(1, WelcomeTabs(shell));
        var documents = Assert.Single(Dockables(shell.Layout).OfType<IDock>(), d => d.Id == "Documents");
        Assert.Equal("Welcome", documents.ActiveDockable?.Id);
        Assert.Equal("Welcome", documents.VisibleDockables![0].Id); // before the tables that open on start
        Assert.Null(shell.Host.ActiveDocument);
        Assert.Null(shell.DocumentTitle); // the title bar shows "DCAD One" with no dangling " — "
    }

    [AvaloniaFact]
    public void OpeningAProject_ClosesIt_AndClosingTheProject_BringsItBack()
    {
        var shell = NewShell();

        shell.Session.Store = NewStore();
        Assert.False(shell.IsWelcomePageOpen);
        Assert.Equal(0, WelcomeTabs(shell));

        shell.Session.Store = null;
        Assert.True(shell.IsWelcomePageOpen);
        Assert.Equal(1, WelcomeTabs(shell));
    }

    [AvaloniaFact]
    public void HelpWelcomePage_ReopensItOnce_WhileAProjectIsOpen()
    {
        var shell = NewShell();
        shell.Session.Store = NewStore();

        shell.Ribbon.FindItem("SH-HELP-05")!.Command.Execute(null);
        shell.Ribbon.FindItem("SH-HELP-05")!.Command.Execute(null);

        Assert.True(shell.IsWelcomePageOpen);
        Assert.Equal(1, WelcomeTabs(shell));
        Assert.Null(shell.Host.ActiveDocument); // the Welcome page is not a document of the project
        Assert.NotNull(shell.Session.Store); // and showing it closes nothing
    }

    [AvaloniaFact]
    public void ClosingItsTab_ThenHelpWelcomePage_OpensItAgain()
    {
        var shell = NewShell();
        var tab = Assert.Single(Dockables(shell.Layout), d => d.Id == "Welcome");

        ((IDock)tab.Owner!).Factory!.CloseDockable(tab);
        Assert.False(shell.IsWelcomePageOpen);

        shell.ShowWelcomePageCommand.Execute(null);
        Assert.True(shell.IsWelcomePageOpen);
        Assert.Equal(1, WelcomeTabs(shell));
    }

    [AvaloniaFact]
    public void Recent_ListsTheRecentFolders_ByName_AndFollowsTheSession()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var missing = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "Gone project");
        settings.Save(settings.Load() with { RecentProjects = [missing] });
        var shell = NewShell(settings);

        var item = Assert.Single(shell.Welcome.Recent);
        Assert.Equal("Gone project", item.Name);
        Assert.Equal(missing, item.Folder);

        shell.Welcome.OpenRecentCommand.Execute(missing); // cannot be read: the session drops it from the list

        Assert.Empty(shell.Welcome.Recent);
        Assert.False(shell.Welcome.HasRecent);
        Assert.True(shell.IsWelcomePageOpen);
    }

    [AvaloniaFact]
    public void OpenRecent_OpensTheProject_AndTheWelcomePageCloses()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "welcome.dcad");
        new Dcad.IO.Project.ProjectStorage().Save(folder, ProjectDocument.Create("Welcome test", DateTimeOffset.UtcNow));
        var shell = NewShell();

        shell.Welcome.OpenRecentCommand.Execute(folder);

        Assert.Equal(folder, shell.Session.ProjectFolder);
        Assert.False(shell.IsWelcomePageOpen);
        Assert.Contains(shell.Welcome.Recent, r => r.Folder == folder);
    }
}
