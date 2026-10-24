// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dock.Avalonia.Controls;
using Dock.Model.Core;

namespace Dcad.App.Tests;

public sealed class MainWindowSmokeTests
{
    // A real AppSettingsStore() reads/writes the user's actual AppData settings file; tests use an
    // isolated temp-file-backed store instead so a developer's saved preferences never leak in.
    private static MainWindowViewModel NewViewModel() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));

    [AvaloniaFact]
    public void MainWindow_Opens_WithTitleFileMenuAndRibbon()
    {
        var window = new MainWindow { DataContext = NewViewModel() };
        try
        {
            window.Show();

            Assert.Equal("dcad", window.Title);
            var menu = Assert.Single(window.GetVisualDescendants().OfType<Menu>());
            Assert.Single(menu.Items); // File only (docs/ui plan step U2.A); the rest is on the ribbon
            var ribbon = Assert.Single(window.GetVisualDescendants().OfType<RibbonView>());
            var tabs = Assert.IsType<RibbonViewModel>(ribbon.DataContext).Tabs.Select(t => t.Id);
            Assert.Equal(["home", "insert", "wiring", "page", "devices", "check", "view", "help"], tabs);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainWindow_FileAndEditMenus_HaveTheProjectLifecycleAndUndoRedoItems()
    {
        var window = new MainWindow { DataContext = NewViewModel() };
        try
        {
            window.Show();

            var menu = Assert.Single(window.GetVisualDescendants().OfType<Menu>());
            var fileMenu = Assert.IsType<MenuItem>(menu.Items[0]);
            var fileHeaders = fileMenu.Items.OfType<MenuItem>().Select(i => i.Header).ToList();

            // New, Open, Save, Save As, Recent | Undo, Redo | Views, Tools, Theme, Language | Settings | Exit
            // (panel toggles moved to the ribbon's View tab, SH-VIEW-01…03)
            Assert.Equal(13, fileHeaders.Count);
            Assert.Contains(Localization.Strings.MenuEditUndo, fileHeaders);
            Assert.Contains(Localization.Strings.MenuEditRedo, fileHeaders);
            Assert.Contains(Localization.Strings.MenuEditSettings, fileHeaders);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainWindow_Opens_WithDefaultDockLayout()
    {
        var window = new MainWindow { DataContext = NewViewModel() };
        try
        {
            window.Show();

            var dock = Assert.Single(window.GetVisualDescendants().OfType<DockControl>());
            var layout = Assert.IsAssignableFrom<IDockable>(dock.Layout);
            var ids = Flatten(layout).ToList();

            Assert.Equal("Root", layout.Id);
            Assert.Contains("Documents", ids);

            // docs/ui shell regions around the documents: left column (navigation + Properties) and Output.
            var visuals = window.GetVisualDescendants().ToList();
            Assert.Single(visuals.OfType<ProjectPaneView>());
            Assert.Single(visuals.OfType<PropertiesPaneView>());
            Assert.Single(visuals.OfType<OutputView>());
        }
        finally
        {
            window.Close();
        }
    }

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
}
