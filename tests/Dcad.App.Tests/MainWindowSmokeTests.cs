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
    public void MainWindow_Opens_WithTitleAndMenu()
    {
        var window = new MainWindow { DataContext = NewViewModel() };
        try
        {
            window.Show();

            Assert.Equal("dcad", window.Title);
            var menu = Assert.Single(window.GetVisualDescendants().OfType<Menu>());
            Assert.Equal(4, menu.Items.Count);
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
            Assert.Contains("ProjectPane", ids);
            Assert.Contains("Documents", ids);
            Assert.Contains("PropertiesPane", ids);
            Assert.Contains("MessagesPane", ids);
            Assert.Contains("CommandPane", ids);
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
