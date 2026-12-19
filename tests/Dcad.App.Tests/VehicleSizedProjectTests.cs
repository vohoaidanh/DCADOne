// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Canvas;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using SkiaSharp;

namespace Dcad.App.Tests;

/// <summary>
/// F6 (D8, D9, V4 in docs/open-questions.md): the app on a vehicle-sized project - opening it, moving over a full page, one edit with a
/// page and a table open, and the Devices table with 10 000 rows. The bounds are loose (a Debug build on a busy machine); the numbers
/// written out are what is compared with the budgets.
/// </summary>
public sealed class VehicleSizedProjectTests
{
    private const int Pages = 50;
    private const int PerPage = 60;

    private static Stopwatch Timed(Action action)
    {
        var timer = Stopwatch.StartNew();
        action();
        Dispatcher.UIThread.RunJobs();
        timer.Stop();
        return timer;
    }

    private static void Say(string what, double milliseconds) =>
        TestContext.Current.SendDiagnosticMessage(string.Create(CultureInfo.InvariantCulture, $"{what}: {milliseconds:F1} ms"));

    /// <summary>50 pages of 60 lamps in rows, each wired to the next one on its page.</summary>
    private static ProjectDocument VehicleSized()
    {
        var devices = new List<Device>();
        var wires = new List<Wire>();
        var sheets = new List<Sheet>();
        for (var p = 0; p < Pages; p++)
        {
            var symbols = new List<SymbolInstance>();
            var graphics = new List<WireGraphic>();
            for (var i = 0; i < PerPage; i++)
            {
                var n = (p * PerPage) + i + 1;
                var device = new Device { Id = DeviceId.New(), Tag = $"E{n}", Description = $"Lamp {n}", Parts = DeviceParts.Only(TestParts.Lamp.Id) };
                var symbol = new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device.Id, Position = new Point2(45 + (i % 12 * 30), 90 + (i / 12 * 35)) };
                if (i > 0)
                {
                    var wire = new Wire
                    {
                        Id = WireId.New(),
                        Number = n.ToString(CultureInfo.InvariantCulture),
                        A = new PinRef(devices[^1].Id, "X1", "2"),
                        B = new PinRef(device.Id, "X1", "1"),
                        CsaMm2 = 0.5,
                        Color = "RD",
                    };
                    wires.Add(wire);
                    graphics.Add(new WireGraphic { Id = WireGraphicId.New(), WireId = wire.Id, Start = new PinGraphicAnchor(symbols[^1].Id, new LocalPinRef("X1", "2")), End = new PinGraphicAnchor(symbol.Id, new LocalPinRef("X1", "1")) });
                }

                devices.Add(device);
                symbols.Add(symbol);
            }

            sheets.Add(new Sheet
            {
                Id = SheetId.New(),
                Number = p + 1,
                Title = $"Page {p + 1}",
                PlotFrameId = PlotFrameDefaults.A3LandscapeId,
                Symbols = ValueDictionary.FromValues(symbols, s => s.Id),
                WireGraphics = ValueDictionary.FromValues(graphics, g => g.Id),
            });
        }

        return UsedParts.Embed(
            ProjectDocument.Create("Vehicle", DateTimeOffset.UnixEpoch) with
            {
                Devices = ValueDictionary.FromValues(devices, d => d.Id),
                Wires = ValueDictionary.FromValues(wires, w => w.Id),
                Sheets = ValueDictionary.FromValues(sheets, s => s.Id),
            },
            TestParts.Catalog);
    }

    [AvaloniaFact]
    public void AVehicleSizedProject_Opens_PansAndTakesAnEdit_WithinItsBudgets()
    {
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var folder = Path.Combine(temp, "vehicle.dcad");
        new ProjectStorage().Save(folder, VehicleSized());
        ProjectStorage.Load(folder); // warm up: the app has read its settings and libraries with the same code

        var read = Timed(() => ProjectStorage.Load(folder)).Elapsed.TotalMilliseconds;
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var window = new MainWindow { DataContext = shell, Width = 1600, Height = 900 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var open = Timed(() => shell.Session.OpenRecentCommand.Execute(folder)).Elapsed.TotalMilliseconds;
            var store = shell.Session.Store!;
            Assert.Equal(Pages * PerPage, store.Current.Devices.Count);

            var page = SchematicPages.For(shell.Host).Active!;
            var document = store.Current;
            var next = Timed(() => shell.CommandLine.Invoke("NEXTPAGE")).Elapsed.TotalMilliseconds;

            // A frame of a pan: the page drawn again at another place, as the canvas does it.
            using var bitmap = new SKBitmap(1600, 900);
            using var canvas = new SKCanvas(bitmap);
            var sheet = document.Sheets[page.SheetId];
            var frames = new List<double>();
            for (var i = 0; i < 40; i++)
            {
                var viewport = new Viewport(new Point2(200 + i, 150), 3.5, 1600, 900);
                var frame = Stopwatch.StartNew();
                BaseLayerCache.DrawLayers(canvas, viewport, page.Scene, document.PlotFrames[sheet.PlotFrameId], sheet, new HashSet<EntityRef>(), document: document);
                canvas.Flush();
                frames.Add(frame.Elapsed.TotalMilliseconds);
            }

            frames.Sort();
            var pan = frames[frames.Count / 2];

            shell.CommandLine.Invoke("DEVICES");
            Dispatcher.UIThread.RunJobs();
            for (var i = 0; i < 100; i++)
            {
                // Warm up: the first edits run code the JIT has not optimized yet (~4x slower), as in ValidatorBenchmarkTests.
                store.Execute(new UpdateDevice(store.Current.Devices.Values.First() with { Description = $"w{i}" }));
            }

            var edits = new List<double>();
            for (var i = 0; i < 15; i++)
            {
                var device = store.Current.Devices.Values.First();
                edits.Add(Timed(() => Assert.True(store.Execute(new UpdateDevice(device with { Description = $"d{i}" })).Succeeded)).Elapsed.TotalMilliseconds);
            }

            edits.Sort();
            var edit = edits[edits.Count / 2];
            Say($"Read {Pages} pages, {Pages * PerPage} devices from disk", read);
            Say("Open it in the app (read, first page, navigators, Devices table)", open);
            Say("Go to the next page", next);
            Say($"Draw one frame of a page with {page.Scene.Items.Count} items", pan);
            Say("One edit, with the Devices table on screen", edit);

            Assert.True(open < 15_000, $"Opening took {open} ms.");
            Assert.True(next < 5_000, $"The next page took {next} ms.");
            Assert.True(pan < 250, $"A frame took {pan} ms.");
            Assert.True(edit < 1_000, $"An edit took {edit} ms.");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheDevicesTable_With10000Rows_Opens_Filters_Sorts_AndTakesAnEdit()
    {
        const int Rows = 10_000;
        var devices = Enumerable.Range(1, Rows).Select(n => new Device { Id = DeviceId.New(), Tag = $"E{n}", Description = $"Lamp {n}", Parts = DeviceParts.Only(TestParts.Lamp.Id) });
        var store = new DocumentStore(
            UsedParts.Embed(ProjectDocument.Create("Table", DateTimeOffset.UnixEpoch) with { Devices = ValueDictionary.FromValues(devices, d => d.Id) }, TestParts.Catalog),
            new CommandContext(TestParts.Catalog));
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        DeviceGridViewModel? model = null;
        Window? window = null;
        try
        {
            var open = Timed(() =>
            {
                model = new DeviceGridViewModel(shell.Host);
                window = new Window { Width = 1200, Height = 800, Content = new DeviceGridView { DataContext = model } };
                window.Show();
            }).Elapsed.TotalMilliseconds;
            var grid = window!.GetVisualDescendants().OfType<DataGrid>().Single();
            Assert.Equal(Rows, model!.Rows.Count);
            Assert.InRange(grid.GetVisualDescendants().OfType<DataGridRow>().Count(), 1, 200); // only what is on screen is made

            var filter = Timed(() => model.FilterText = "lamp 99").Elapsed.TotalMilliseconds;
            Assert.Equal(111, model.Rows.Count(model.Matches));
            var clear = Timed(() => model.FilterText = string.Empty).Elapsed.TotalMilliseconds;
            var tag = grid.Columns.First(c => c.SortMemberPath is "Tag" || Equals(c.Header, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnTag));
            var sort = Timed(() => tag.Sort(System.ComponentModel.ListSortDirection.Descending)).Elapsed.TotalMilliseconds;
            for (var i = 0; i < 40; i++)
            {
                model.Rows[i].Description = $"w{i}"; // warm up, as above
            }

            var edits = new List<double>();
            for (var i = 0; i < 9; i++)
            {
                var row = model.Rows[i * 100];
                edits.Add(Timed(() => row.Description = $"changed {i}").Elapsed.TotalMilliseconds);
            }

            edits.Sort();
            var edit = edits[edits.Count / 2];
            Assert.Equal("changed 0", store.Current.Devices[model.Rows[0].Id].Description);
            Say($"Devices table, {Rows} rows: open", open);
            Say("filter", filter);
            Say("clear the filter", clear);
            Say("sort", sort);
            Say("edit one cell", edit);

            Assert.True(open < 10_000, $"Opening the table took {open} ms.");
            Assert.True(Math.Max(filter, clear) < 3_000, $"Filtering took {filter} / {clear} ms.");
            Assert.True(sort < 5_000, $"Sorting took {sort} ms.");
            Assert.True(edit < 1_500, $"An edit took {edit} ms.");
        }
        finally
        {
            window?.Close();
            model?.Dispose();
        }
    }
}
