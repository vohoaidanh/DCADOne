// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dock.Avalonia.Controls;

namespace Dcad.App.Tests;

public sealed class MainWindowSmokeTests
{
    [AvaloniaFact]
    public void MainWindow_Opens_WithTitleAndMenu()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel() };

        window.Show();

        Assert.Equal("dcad", window.Title);
        var menu = Assert.Single(window.GetVisualDescendants().OfType<Menu>());
        Assert.Equal(4, menu.Items.Count);

        window.Close();
    }

    [AvaloniaFact]
    public void MainWindow_Opens_WithDockLayout()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel() };

        window.Show();

        var dock = Assert.Single(window.GetVisualDescendants().OfType<DockControl>());
        Assert.NotNull(dock.Layout);
        Assert.Equal("Root", dock.Layout.Id);

        window.Close();
    }
}
