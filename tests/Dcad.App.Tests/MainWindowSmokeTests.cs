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
    public void MainWindow_Opens_WithTitleAndRibbon_AndNoMenuBar()
    {
        var window = new MainWindow { DataContext = NewViewModel() };
        try
        {
            window.Show();

            Assert.Equal("DCAD One", window.Title);
            Assert.Empty(window.GetVisualDescendants().OfType<Menu>()); // File opens the backstage (SH-07)
            var ribbon = Assert.Single(window.GetVisualDescendants().OfType<RibbonView>());
            var tabs = Assert.IsType<RibbonViewModel>(ribbon.DataContext).Tabs.Select(t => t.Id);
            Assert.Equal(["home", "insert", "wiring", "page", "devices", "check", "library", "output", "view", "help"], tabs);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheBackstage_ListsTheSpecItems_AndOpensOnNewWithoutAProject()
    {
        var vm = NewViewModel();
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show();

            // SH-07: Info, New, Open, Recent | Save, Save as, Close | Import, Export, Print | Settings, Exit
            var items = vm.Backstage.Items;
            Assert.Equal(12, items.Count(i => !i.IsSeparator));
            Assert.Equal(3, items.Count(i => i.IsSeparator));
            Assert.Equal(["SH-FILE-01", "SH-FILE-02", "SH-FILE-04", "SH-FILE-09"], items.Where(i => i.IsPage).Select(i => i.Id)); // RP-09: Export is a page
            Assert.All(items.Where(i => i.Id is "SH-FILE-07" or "SH-FILE-08"), i => Assert.False(i.IsAvailable));
            Assert.All(items.Where(i => i.Id is "SH-FILE-09" or "SH-FILE-10"), i => Assert.True(i.IsAvailable)); // S8: Export PDF, Print

            vm.Backstage.OpenCommand.Execute(null);

            Assert.True(vm.Backstage.IsOpen);
            Assert.True(vm.Backstage.IsNewPage);
            vm.Backstage.CloseCommand.Execute(null);
            Assert.False(vm.Backstage.IsOpen);

            // RP-09 File ▸ Export: PDF and tables run their commands; DXF and SVG show the step that brings them.
            items.Single(i => i.Id == BackstageViewModel.ExportPageId).Command!.Execute(null);
            Assert.True(vm.Backstage.IsExportPage);
            Assert.Equal([true, true, false, false], vm.Backstage.ExportChoices.Select(c => c.IsAvailable));
            Assert.All(vm.Backstage.ExportChoices.Where(c => !c.IsAvailable), c => Assert.NotNull(c.Later));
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
            Assert.Single(visuals.OfType<Dcad.Modules.Schematic.Navigation.ProjectTabView>()); // the Schematic workspace's first navigation tab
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
