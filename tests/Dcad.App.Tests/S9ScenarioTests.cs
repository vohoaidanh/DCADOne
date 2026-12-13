// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Dcad.App.Output;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.IO.Project;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.PartEditor.Views;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using Dcad.Plugins.DrcBasic;
using Dcad.Sdk.Drc;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>
/// S9 (acceptance.md §S9), run by the agent through the shell before the owner's run: a library of one's own, a part with
/// a symbol drawn in the editor, a connector, a page drawn with the fast tools, checks, outputs, a package and a reopen.
/// Each step names its line of the scenario; what the owner judges by eye (the look of the PDF, the language of every
/// caption) stays with the owner's run.
/// </summary>
public sealed class S9ScenarioTests : IDisposable
{
    private const Dcad.Drawing.ToolModifiers None = Dcad.Drawing.ToolModifiers.None;

    private readonly string _folder = Directory.CreateTempSubdirectory("dcad-s9-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Answers each New component dialog with the next answer.</summary>
    private sealed class Answers : Dcad.App.Services.IDialogService
    {
        public Queue<Action<NewPartViewModel>> Next { get; } = new();

        public Task ShowAsync(object dialog)
        {
            if (dialog is NewPartDialog { DataContext: NewPartViewModel viewModel } && Next.TryDequeue(out var answer))
            {
                answer(viewModel);
                Assert.True(viewModel.CreateCommand.CanExecute(null), viewModel.StartError ?? viewModel.IdError);
                viewModel.CreateCommand.Execute(null);
            }

            return Task.CompletedTask;
        }
    }

    [AvaloniaFact]
    public async Task S9_TheSchematicWorkspace_DoesAWholeJob()
    {
        var settings = new AppSettingsStore(Path.Combine(_folder, "settings", "settings.json"));
        using var library = new LibraryService(settings, Path.Combine(RepoRoot(), "library"), Path.Combine(_folder, "my"), deleteFile: File.Delete);
        var answers = new Answers();
        var shell = new MainWindowViewModel(settings, dialogs: answers, libraryService: library);

        // 1. My library exists; a new library "ACME" in a new folder.
        Assert.Contains(library.Sources, s => s.Id == LibraryService.DefaultUserId);
        var acmeFolder = Path.Combine(_folder, "acme");
        Assert.True(library.CreateSource(acmeFolder, "acme", "ACME").Succeeded);

        // 2, 3. The valve (P9, ADR 0023 §2 - a part has no drawing): its symbol drawn in the symbol editor, two pins and the
        // tag; then the part made from that symbol, saved to ACME.
        shell.CommandLine.Invoke("NEWSYMBOL user.sym/valve");
        Dispatcher.UIThread.RunJobs();
        var drawing = EditorOf(shell, "user.sym/valve", "View:library.symbol:");
        drawing.SetTool(Dcad.Drawing.DrawTools.Rectangle);
        Press(drawing, -5, -2.5);
        Press(drawing, 5, 2.5);
        drawing.KeyPressed("N", None);
        Press(drawing, -10, 0);
        Press(drawing, 10, 0);
        drawing.KeyPressed("K", None);
        Press(drawing, -5, 5);
        drawing.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(await drawing.SaveAsync(), Said(drawing));
        await library.ReloadAsync();

        answers.Next.Enqueue(d =>
        {
            d.Maker = "ACME";
            d.PartNumber = "SV-12";
            d.Starts.Single(s => s.Start.Id == "symbol").IsSelected = true;
            d.SelectedSymbol = d.Symbols.Single(s => s.Value == "user.sym/valve");
            d.SelectedTarget = d.Targets.Single(t => t.Value == "acme");
        });
        shell.CommandLine.Invoke("NEWPART");
        Dispatcher.UIThread.RunJobs();
        var valve = EditorOf(shell, "acme/sv-12");
        Assert.Equal(["1", "2"], valve.Pins.Select(p => p.Pin));
        valve.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(await valve.SaveAsync(), Said(valve));

        // 4. NEWCONNECTOR 2 x 6, saved to ACME.
        answers.Next.Enqueue(d =>
        {
            d.Maker = "ACME";
            d.PartNumber = "ECU-12";
            Assert.Equal("connector", d.Start!.Start.Id);
            d.SelectedTarget = d.Targets.Single(t => t.Value == "acme");
        });
        shell.CommandLine.Invoke("NEWCONNECTOR");
        Dispatcher.UIThread.RunJobs();
        var connector = EditorOf(shell, "acme/ecu-12");
        Assert.Equal(12, connector.Pins.Count);
        connector.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(await connector.SaveAsync(), Said(connector));
        await library.ReloadAsync();
        Assert.True(library.Catalog.TryGetPart(PartId.Parse("acme/sv-12"), out _));
        Assert.True(library.Catalog.TryGetPart(PartId.Parse("acme/ecu-12"), out _));

        // 5. A new project; two fuses of 20 A, a relay coil and its contact, a lamp, the valve, a switch; wired.
        var store = new DocumentStore(ProjectDocument.Create("S9", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        var sheet = SheetId.New();
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = sheet, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        shell.Session.Store = store;
        var page = SchematicPages.For(shell.Host).Open(sheet)!;

        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(page, 60, 60);
        Click(page, 60, 140);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(page, 120, 60); // K1, a device with no part yet (ADR 0023 §3)
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-no"));
        var contactOptions = page.PlacementOptions!.Symbol!;
        contactOptions.SelectedDevice = contactOptions.DeviceChoices.Single(c => c.Adds && c.Label.StartsWith("K1", StringComparison.Ordinal)); // same tag, same device
        Click(page, 120, 140);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/lamp"));
        Click(page, 200, 60);
        shell.CommandLine.Invoke("PLACEPART acme/sv-12");
        Click(page, 200, 140);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/switch-toggle"));
        Click(page, 280, 60);
        page.UseSelect();

        var tags = store.Current.Devices.Values.Select(d => d.Tag).Order().ToList();
        Assert.Equal(6, tags.Count); // F1, F2, K1, E1, the valve, S1
        Assert.Equal(7, store.Current.Sheets[sheet].Symbols.Count); // the relay twice

        var f1 = Device(store, "F1");
        var lamp = store.Current.Devices.Values.Single(d => d.Tag.StartsWith('E'));
        Wire(page, store, f1, lamp);
        var f2 = Device(store, "F2");
        var valveDevice = store.Current.Devices.Values.Single(d => DeviceParts.MainId(d) == PartId.Parse("acme/sv-12"));
        Wire(page, store, f2, valveDevice);
        Assert.Equal(2, store.Current.Wires.Count);

        // a third fuse into the wire F1 - lamp
        var path = page.Scene.Items.OfType<WireRenderItem>().First().Points;
        var longest = Enumerable.Range(0, path.Count - 1).MaxBy(i => Math.Abs(path[i + 1].X - path[i].X) + Math.Abs(path[i + 1].Y - path[i].Y));
        var middle = new Point2((path[longest].X + path[longest + 1].X) / 2, (path[longest].Y + path[longest + 1].Y) / 2);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        var at = PointerFor(page, middle);
        page.PointerMove(at);
        page.PointerDown(at);
        page.PointerUp(at);
        page.UseSelect();
        Assert.Equal(3, store.Current.Wires.Count);

        // 6. RETAG the page; F2 edits a tag and a value.
        var retag = new RetagViewModel(store, [], sheet, (_, _) => { }) { Scope = RetagScope.Page };
        retag.RenumberCommand.Execute(null);
        Assert.Null(retag.Error);
        var fuse = Device(store, "F1");
        page.State.ReplaceSelection([EntityRef.Of(store.Current.Sheets[sheet].Symbols.Values.First(s => s.DeviceId == fuse.Id).Id)]);
        shell.CommandLine.Invoke("EDITTEXT");
        var box = page.InPlaceEdit!;
        box.Fields[0].Text = "F10";
        box.Fields[2].Text = "15";
        Assert.True(box.Apply(), box.Error);
        Assert.Equal("15 A", DeviceProperties.Display(store.Current, library.Catalog, store.Current.Devices[fuse.Id])); // its function's value

        // 7. GENERICPARTS lists the devices still generic.
        shell.CommandLine.Invoke("GENERICPARTS");

        // 9. DRC: no error.
        var document = store.Current;
        var issues = DrcRunner.Run(new DrcContext(document, DerivedModel.For(document, library.Catalog), library.Catalog), BasicDrcRules.All);
        Assert.Empty(issues.Where(i => i.Severity == DrcSeverity.Error).Select(i => $"{i.RuleId}: {i.Message}"));

        // 10. The PDF of every page, the tables in Excel.
        var pdf = Path.Combine(_folder, "s9.pdf");
        var export = new ExportPdfViewModel(document, library.Catalog, sheet, pdf, print: false, (_, _) => { });
        await export.ExportCommand.ExecuteAsync(null);
        Assert.Null(export.Error);
        Assert.True(new FileInfo(pdf).Length > 0);
        var tables = new ExportTablesViewModel(document, library.Catalog, [new Dcad.Plugins.Excel.ExcelReportRenderer()], _folder, (_, _) => { }, null, now: () => DateTimeOffset.UnixEpoch);
        await tables.ExportCommand.ExecuteAsync(null);
        Assert.Null(tables.Error);

        // 11. ACME as a package; the source removed, the package imported: the project still shows the same parts.
        var package = Path.Combine(_folder, "acme.dcadlib");
        await using (var output = File.Create(package))
        {
            Assert.True(library.ExportPackage("acme", output, _ => true).Succeeded);
        }

        Assert.True(library.RemoveSource("acme").Succeeded);
        Assert.True(DeviceParts.TryMain(store.Current, library.Catalog, valveDevice, out _)); // the project's own copy
        await using (var input = File.OpenRead(package))
        {
            Assert.True(library.ImportPackage(input, Path.Combine(_folder, "acme-imported"), replace: false).Succeeded);
        }

        await library.ReloadAsync();
        Assert.True(library.Catalog.TryGetPart(PartId.Parse("acme/sv-12"), out _));

        // 12. Save and reopen: identical.
        var folder = Path.Combine(_folder, "S9.dcad");
        new ProjectStorage().Create(folder, store.Current);
        var reopened = ProjectStorage.Load(folder).Document;
        Assert.Equal(ProjectFormat.Serialize(store.Current), ProjectFormat.Serialize(reopened));
    }

    private static string Said(PartEditorViewModel editor) =>
        editor.Message + " | " + string.Join("; ", editor.Session.Checks.Select(c => $"{c.Severity}: {c.Message}"));

    private static Device Device(DocumentStore store, string tag) => store.Current.Devices.Values.Single(d => d.Tag == tag);

    /// <summary>A wire from the first free pin of <paramref name="from"/> to the first free pin of <paramref name="to"/>.</summary>
    private static void Wire(SheetEditorViewModel page, DocumentStore store, Device from, Device to)
    {
        PinMarkerRenderItem FreePin(Device device) => page.Scene.Items.OfType<PinMarkerRenderItem>()
            .First(m => !m.Connected && store.Current.Sheets[page.SheetId].Symbols.TryGetValue(new SymbolInstanceId(m.Owner.Id), out var s) && s.DeviceId == device.Id);
        var (a, b) = (FreePin(from).Position, FreePin(to).Position);
        page.UseWire();
        page.PointerDown(a);
        page.PointerUp(a);
        page.PointerMove(b);
        page.PointerDown(b);
        page.PointerUp(b);
        page.UseSelect();
    }

    private static Point2 PointerFor(SheetEditorViewModel editor, Point2 target)
    {
        var probe = new Point2(300, 250);
        editor.PointerMove(probe);
        var pins = PinFacing.PinsOf(editor.State.Ghost!);
        var middle = new Point2(pins.Average(p => p.Position.X), pins.Average(p => p.Position.Y));
        return probe + (target - middle);
    }

    private static void Click(SheetEditorViewModel page, double x, double y)
    {
        page.PointerMove(new Point2(x, y));
        page.PointerDown(new Point2(x, y));
        page.PointerUp(new Point2(x, y));
    }

    private static void Press(PartEditorViewModel editor, double x, double y)
    {
        editor.PointerPressed(new Point2(x, y), None, 1, 0.5);
        editor.PointerReleased(new Point2(x, y), None);
    }

    private static PartEditorViewModel EditorOf(MainWindowViewModel shell, string itemId, string kind = "View:library.part:")
    {
        var tab = Tabs(shell.Layout).Single(d => d.Id is { } id && id.StartsWith(kind, StringComparison.Ordinal) && id.EndsWith(itemId, StringComparison.Ordinal));
        var content = Assert.IsType<Func<IServiceProvider, object>>(((Dock.Model.Avalonia.Controls.Document)tab).Content)(null!);
        return Assert.IsType<PartEditorViewModel>(((PartEditorView)content).DataContext);
    }

    private static IEnumerable<IDockable> Tabs(IDockable dockable)
    {
        yield return dockable;
        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children.SelectMany(Tabs))
            {
                yield return child;
            }
        }
    }

    private static string RepoRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "library", "symbols")))
        {
            root = root.Parent;
        }

        return root!.FullName;
    }
}
