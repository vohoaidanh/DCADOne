// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Wires;

namespace Dcad.App.Tests;

/// <summary>Removing a symbol from a page takes the wires of its device with it; the data grids are drawn at all.</summary>
public sealed class RemoveSymbolWiresAndGridTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SymbolInstanceId S1, WireId Drawn, WireId Undrawn, DeviceId E1);

    /// <summary>E1 and E2 on a page, joined by a drawn wire (E1.2 to E2.1); E1.1 also has a wire in the list that no page draws.</summary>
    private static Project NewProject(bool secondSymbolOfE1 = false)
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Remove", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2, e3) = (DeviceId.New(), DeviceId.New(), DeviceId.New());
        var (s1, s2, s3) = (SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New());
        var (drawn, undrawn) = (WireId.New(), WireId.New());
        var commands = new List<IDocumentCommand>
        {
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e3, Tag = "E3", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(250, 100) }),
            new AddWire(new Wire { Id = drawn, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = drawn, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
            new AddWire(new Wire { Id = undrawn, Number = "6", A = new PinRef(e1, "X1", "1"), B = new PinRef(e3, "X1", "1"), CsaMm2 = 1.5, Color = "BK" }),
        };
        if (secondSymbolOfE1)
        {
            commands.Add(new PlaceSymbol(Page, new SymbolInstance { Id = s3, DeviceId = e1, Position = new Point2(150, 200) }));
        }

        Assert.True(store.Execute(new Transaction("Set up", commands)).Succeeded);
        shell.Session.Store = store;
        return new Project(shell, store, s1, drawn, undrawn, e1);
    }

    [AvaloniaFact]
    public void DeletingTheLastSymbolOfADevice_DeletesTheDeviceAndAllItsWires_InOneStep()
    {
        var p = NewProject();
        var editor = SchematicPages.For(p.Shell.Host).Open(Page)!;
        editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        var steps = p.Store.UndoSteps.Count;

        Assert.True(editor.DeleteSelection(withDevices: false));

        var after = p.Store.Current;
        Assert.False(after.Devices.ContainsKey(p.E1)); // CR-06: deleted for real, nothing kept elsewhere
        Assert.False(after.Wires.ContainsKey(p.Drawn));
        Assert.False(after.Wires.ContainsKey(p.Undrawn)); // even the one no page drew
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);

        p.Store.Undo();
        Assert.True(p.Store.Current.Devices.ContainsKey(p.E1));
        Assert.True(p.Store.Current.Wires.ContainsKey(p.Drawn));
        Assert.True(p.Store.Current.Wires.ContainsKey(p.Undrawn));
        Assert.Single(p.Store.Current.Sheets[Page].WireGraphics);
    }

    [AvaloniaFact]
    public void WhenTheDeviceHasAnotherSymbol_OnlyTheWiresDrawnToTheRemovedOneGo()
    {
        var p = NewProject(secondSymbolOfE1: true);
        var editor = SchematicPages.For(p.Shell.Host).Open(Page)!;
        editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);

        Assert.True(editor.DeleteSelection(withDevices: false));

        Assert.True(p.Store.Current.Devices.ContainsKey(p.E1)); // still drawn by its other symbol
        Assert.False(p.Store.Current.Wires.ContainsKey(p.Drawn)); // drawn to the deleted symbol
        Assert.True(p.Store.Current.Wires.ContainsKey(p.Undrawn));
    }

    [AvaloniaFact]
    public void TheDevicesTable_DeletesTheSelectedDevices_WithTheirSymbolsAndWires()
    {
        var p = NewProject();
        using var grid = new DeviceGridViewModel(p.Shell.Host);
        grid.SelectRows(grid.Rows.Where(r => r.Id == p.E1));

        Assert.True(grid.DeleteSelected());

        Assert.False(p.Store.Current.Devices.ContainsKey(p.E1));
        Assert.Empty(p.Store.Current.Wires);
        Assert.Single(p.Store.Current.Sheets[Page].Symbols); // E2's
        p.Store.Undo();
        Assert.True(p.Store.Current.Devices.ContainsKey(p.E1));
    }

    [AvaloniaFact]
    public void TheWiresTable_DeletesTheSelectedWires_WithEveryDrawing()
    {
        var p = NewProject();
        using var list = new WireListViewModel(p.Shell.Host);

        Assert.True(list.Delete([p.Drawn]));

        Assert.False(p.Store.Current.Wires.ContainsKey(p.Drawn));
        Assert.Empty(p.Store.Current.Sheets[Page].WireGraphics);
        Assert.Equal(3, p.Store.Current.Devices.Count); // devices are not touched
    }

    [AvaloniaFact]
    public void DelOnTheTables_DeletesTheSelectedRows_ThroughCommands()
    {
        var p = NewProject();
        var window = new MainWindow { DataContext = p.Shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // The tables take Del before the DataGrid (which marks it handled) and before the window's DELETE for the page.
            void PressDelOn(string viewId, Func<DataGrid, bool> isGrid, Func<object, bool> selects)
            {
                p.Shell.OpenView(viewId);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                var grid = window.GetVisualDescendants().OfType<DataGrid>().Single(isGrid);
                grid.SelectedItems.Clear();
                foreach (var row in grid.ItemsSource!.Cast<object>().Where(selects).ToList())
                {
                    grid.SelectedItems.Add(row);
                }

                grid.Focus();
                window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
                Dispatcher.UIThread.RunJobs();
            }

            PressDelOn("schematic.wires", g => g.DataContext is WireListViewModel, r => ((WireRowViewModel)r).Id == p.Undrawn);
            Assert.False(p.Store.Current.Wires.ContainsKey(p.Undrawn));
            Assert.True(p.Store.Current.Wires.ContainsKey(p.Drawn));

            PressDelOn("schematic.devices", g => g.DataContext is DeviceGridViewModel, r => ((DeviceRowViewModel)r).Id == p.E1);
            Assert.False(p.Store.Current.Devices.ContainsKey(p.E1));
            Assert.Empty(p.Store.Current.Wires);
            Assert.DoesNotContain("DELETE", p.Shell.CommandLine.History);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheDevicesTab_ShowsARowForEveryDevice()
    {
        var p = NewProject();
        var window = new MainWindow { DataContext = p.Shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            p.Shell.OpenView("schematic.devices");
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            var rows = window.GetVisualDescendants().OfType<DataGridRow>().ToList();
            Assert.Equal(3, rows.Count); // an unstyled DataGrid builds none: the tab stays blank
            Assert.NotEmpty(window.GetVisualDescendants().OfType<DataGridColumnHeader>());
        }
        finally
        {
            window.Close();
        }
    }
}
