// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>
/// The agent's usability run (2026-11-30): an automotive electrical engineer starts a project for a fuel pump circuit and goes
/// through it as a person does - a new project, a page, parts placed and wired, a smaller paper, a cover and a contents page, the
/// plot frames. Every step is shown on the real main window and captured; <c>DCAD_WALKTHROUGH=&lt;folder&gt;</c> keeps the pictures.
/// </summary>
public sealed class EngineerWalkthroughTests
{
    [AvaloniaFact]
    public void AFuelPumpCircuit_FromANewProject_ToCoverAndContents()
    {
        var output = Environment.GetEnvironmentVariable("DCAD_WALKTHROUGH") is { Length: > 0 } kept ? kept
            : Path.Combine(Path.GetTempPath(), "dcad-walkthrough-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var folder = Path.Combine(temp, "fuel-pump.dcad");
        var document = ProjectDocument.Create("Fuel pump circuit", DateTimeOffset.UtcNow) with
        {
            Meta = new ProjectMeta { Name = "Fuel pump circuit", Description = "Electric fuel pump with relay and fuse", CreatedAt = DateTimeOffset.UtcNow },
        };
        new ProjectStorage().Save(folder, document with { Sheets = Dcad.Core.Collections.ValueDictionary.FromValues([new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = document.Settings.DefaultPlotFrameId }], x => x.Id) }); // as New project makes it

        var settings = new AppSettingsStore(Path.Combine(temp, "settings.json"));
        var shell = new MainWindowViewModel(settings, libraryService: new Dcad.App.Parts.LibraryService(settings, defaultUserRoot: Path.Combine(temp, "My library")));
        var window = new MainWindow { DataContext = shell, Width = 1600, Height = 900 };
        var step = 0;
        var log = new List<string>();
        void Shot(string name)
        {
            Save(window, Path.Combine(output, $"{++step:00}-{name}.png"));
            log.Add($"{step:00} {name}: " + string.Join(" | ", shell.CommandLine.History.TakeLast(3)));
        }

        try
        {
            window.Show();
            var loading = shell.Library.ReloadAsync(); // the app reads its libraries in the background at start
            while (!loading.IsCompleted)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(10);
            }

            shell.Session.OpenRecentCommand.Execute(folder);
            Dispatcher.UIThread.RunJobs();
            Shot("new-project-opened");

            var page = SchematicPages.For(shell.Host).Active!;
            Shot("first-page");

            void Click(double x, double y)
            {
                page.PointerMove(new Point2(x, y));
                page.PointerDown(new Point2(x, y));
                page.PointerUp(new Point2(x, y));
            }

            // Battery, fuse, relay, pump - placed left to right, each from its part.
            (string Part, double X, double Y)[] parts =
            [
                ("generic/battery-12v-60ah", 60, 150), ("generic/fuse-ato-15a", 120, 190), ("generic/micro-relay-5pin", 200, 170), ("generic/motor", 290, 150),
            ];
            log.Add("sources: " + string.Join("; ", shell.Library.Sources.Select(x => x.Id + "@" + x.Path + " parts=" + x.PartCount)) + " problems: " + string.Join("; ", shell.Library.Problems.Take(5).Select(x => x.ToString())));
            log.Add("catalog: " + shell.Library.Catalog.Parts.Count() + " parts; store parts: " + shell.Session.Store!.Context.Parts.Parts.Count());
            foreach (var (part, x, y) in parts)
            {
                if (!page.UsePlacePart(PartId.Parse(part)))
                {
                    log.Add("cannot place " + part);
                    continue;
                }

                page.PointerMove(new Point2(x, y));
                if (part.EndsWith("relay-5pin", StringComparison.Ordinal))
                {
                    Shot("placing-relay-ghost");
                }

                Click(x, y);
                page.Cancel();
            }

            Dispatcher.UIThread.RunJobs();
            Shot("parts-placed");
            var store = shell.Session.Store!;
            log.Add("devices: " + string.Join(", ", store.Current.Devices.Values.Select(d => $"{d.Tag}={DeviceParts.MainId(d)}")));
            log.Add("pins: " + string.Join("; ", page.Scene.Items.OfType<PinMarkerRenderItem>().Select(p => p.Pin.ToString())));

            // A wire from the first free pin to the third one.
            page.UseWire();
            var markers = page.Scene.Items.OfType<PinMarkerRenderItem>().ToList();
            var first = markers[0].Position;
            page.PointerMove(first);
            page.PointerDown(first);
            page.PointerUp(first);
            page.PointerMove(markers[2].Position);
            Shot("drawing-a-wire");
            page.PointerDown(markers[2].Position);
            page.PointerUp(markers[2].Position);
            page.Cancel();
            Dispatcher.UIThread.RunJobs();
            Shot("first-wire");
            log.Add("wires: " + store.Current.Wires.Count);

            // A smaller paper: A4 - the page says what leaves it.
            var properties = new PagePropertiesViewModel(store, page.SheetId, shell.Library.PlotFrames) { SelectedPlotFrameId = PlotFrameDefaults.A4LandscapeId };
            properties.ApplyCommand.Execute(null);
            var dialog = new PagePropertiesDialog { DataContext = properties, Width = 740, Height = 500 };
            dialog.Show();
            Dispatcher.UIThread.RunJobs();
            Save(dialog, Path.Combine(output, $"{++step:00}-page-properties-smaller-frame.png"));
            log.Add($"{step:00} frame warning: {properties.FrameWarning} (move inside offered: {properties.CanMoveInside})");
            if (properties.CanMoveInside)
            {
                properties.MoveInsideCommand.Execute(null);
            }

            dialog.Close();
            Dispatcher.UIThread.RunJobs();
            Shot("after-move-inside");

            shell.CommandLine.Invoke("NEWCOVER");
            Dispatcher.UIThread.RunJobs();
            Shot("cover-page");
            shell.CommandLine.Invoke("NEWCONTENTS");
            Dispatcher.UIThread.RunJobs();
            Shot("contents-page");

            shell.CommandLine.Invoke("PLOTFRAMES");
            Dispatcher.UIThread.RunJobs();
            Shot("plot-frames");

            // A part the library lacks: a Bosch main relay, from the relay type.
            var start = new Dcad.Modules.Library.PartEditor.Editor.NewPartViewModel(shell.Host);
            start.ChooseKindCommand.Execute(start.Kinds.Single(c => c.Start.Id == "relay"));
            start.NextCommand.Execute(null);
            start.NextCommand.Execute(null);
            start.Maker = "Bosch";
            start.PartNumber = "0 332 019 150";
            var gallery = new Dcad.Modules.Library.PartEditor.Views.NewPartDialog { DataContext = start, Width = 900, Height = 660 };
            gallery.Show();
            Dispatcher.UIThread.RunJobs();
            Save(gallery, Path.Combine(output, $"{++step:00}-new-component.png"));
            log.Add($"{step:00} new component: can save {start.SaveCommand.CanExecute(null)}; id {start.IdText}; to do {start.ToDo}");
            gallery.Close();

            shell.CommandLine.Invoke("EDITPART generic/micro-relay-5pin");
            Dispatcher.UIThread.RunJobs();
            Shot("component-editor");
        }
        finally
        {
            File.WriteAllLines(Path.Combine(output, "log.txt"), log);
            window.Close();
        }
    }

    private static void Save(Window window, string path)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(path, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }
}
