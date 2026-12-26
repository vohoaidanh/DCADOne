// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dcad.App.Output;
using Dcad.App.Parts;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.PartEditor.Views;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Creation;
using Dcad.Modules.Library.Sources;
using Dcad.Modules.Library.Upkeep;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>
/// S9 (acceptance.md §S9), run by the agent before the owner's run: the whole job in the app's own window on empty settings, every dialog
/// the real one, once in English and once in Vietnamese. Each step names its line of the scenario. What is on screen is read for words of
/// the other language (<see cref="WholeAppRun"/>); the look of the PDF stays with the owner.
/// </summary>
[Collection(nameof(AppLanguage))]
public sealed class S9ScenarioTests
{
    private const Dcad.Drawing.ToolModifiers None = Dcad.Drawing.ToolModifiers.None;

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void S9_TheSchematicWorkspace_DoesAWholeJob(string language)
    {
        using var app = new WholeAppRun(language, "scenario");
        var (shell, library) = (app.Shell, app.Library);
        WholeAppRun.Wait(library.ReloadAsync());
        app.Look("first start");

        // 1. My library exists; Settings > Libraries > New library "ACME" in a new folder.
        Assert.Contains(library.Sources, s => s.Id == LibraryService.DefaultUserId);
        app.Answers.Enqueue(dialog =>
        {
            var sources = Assert.IsType<SourcesViewModel>(dialog.GetVisualDescendants().OfType<SourcesView>().Single().DataContext);
            sources.StartCreateCommand.Execute(null);
            sources.NewName = "ACME";
            sources.NewId = "acme";
            sources.NewFolder = Path.Combine(app.Folder, "acme");
            sources.CreateCommand.Execute(null);
            Assert.False(sources.IsError, sources.Message);
            return Task.CompletedTask;
        });
        app.Run("LIBSOURCES");
        Assert.Contains(library.Sources, s => s.Id == "acme");

        // 2. The company's plot frame: A3 with the ISO title block, kept in ACME, used by new projects.
        app.Answer<NewPlotFrameViewModel>(d =>
        {
            d.SelectedStart = d.Starts.Single(s => s is { IsBlank: true, Frame.Format.Paper: "A3" });
            d.NextCommand.Execute(null);
            d.SelectedTitleBlock = d.TitleBlocks.Single(t => t.Block?.Id == RevisionTitleBlock.Id);
            d.NextCommand.Execute(null);
            d.Name = "ACME A3";
            d.Target = d.Targets.Single(t => t.SourceId == "acme");
            d.CreateCommand.Execute(null);
            Assert.Null(d.Error);
        });
        app.Run("NEWPLOTFRAME");
        app.Look("plot frame editor");
        app.Run("PLOTFRAMES");
        var frames = Assert.IsType<PlotFramesViewModel>(app.Window.GetVisualDescendants().OfType<PlotFramesView>().Single().DataContext);
        frames.Selected = frames.Cards.Single(c => c.Id == "acme/acme-a3");
        frames.UseForNewProjectsCommand.Execute(null);
        app.Look("plot frames");

        // 3. The valve (P9, ADR 0023 §2 - a part has no drawing): its symbol drawn in the symbol editor, two pins and the tag; then the part
        // made from that symbol, saved to ACME.
        app.Answer<NewSymbolViewModel>(d =>
        {
            Assert.False(d.DrawCommand.CanExecute(null)); // what it draws is asked, never assumed
            d.SelectedType = d.Types.Single(t => t.Type.Id.Value == "dcad/solenoid");
            d.ChooseStartCommand.Execute(d.Starts.Single(c => c.Start == SymbolStart.Blank));
            d.Name = "Valve";
            d.DrawCommand.Execute(null);
        });
        app.Run("NEWSYMBOL");
        var drawing = EditorOf(shell, "user.sym/valve", "View:library.symbol:");
        drawing.SetTool(Dcad.Drawing.DrawTools.Rectangle);
        Press(drawing, -5, -2.5);
        Press(drawing, 5, 2.5);
        drawing.KeyPressed("N", None);
        Press(drawing, -10, 0);
        Press(drawing, 10, 0);
        drawing.KeyPressed("K", None);
        Press(drawing, -5, 5);
        app.Look("symbol editor");
        drawing.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(WholeAppRun.Wait(drawing.SaveAsync()), Said(drawing));
        WholeAppRun.Wait(library.ReloadAsync());

        // One page (CR-55): a solenoid valve, drawn by the symbol just made, its number; saved from the dialog.
        app.Answer<NewPartViewModel>(d =>
        {
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "electrical/loads/solenoid"));
            var piece = Assert.Single(d.Pieces);
            piece.SelectedDrawing = piece.Drawings.Single(c => c.Symbol.Id.Value == "user.sym/valve");
            Assert.Equal([("1", "1"), ("2", "2")], piece.Points.Select(p => (p.Point, p.Pin)));
            Number(d, "SV-12");
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        app.Answer<NewPartViewModel>(d =>
        {
            Assert.Equal((true, "SV-12"), (d.IsEditing, d.PartNumber)); // edited on the page it was made on (CR-56)
            Assert.Equal(["1", "2"], Assert.Single(d.Pieces).Points.Select(p => p.Pin));
            app.Look(app.Dialog!, "component again");
            d.CancelCommand.Execute(null);
        });
        app.Run("EDITCOMPONENT acme/sv-12");
        WholeAppRun.Wait(app.Shown);

        // 4. A connector of 2 x 6, saved to ACME.
        app.Answer<NewPartViewModel>(d =>
        {
            Assert.Equal("connector", d.Kind!.Start.Id);
            Number(d, "ECU-12");
        });
        app.Run("NEWCONNECTOR");
        WholeAppRun.Wait(app.Shown);
        WholeAppRun.Wait(library.ReloadAsync());
        Assert.True(library.Catalog.TryGetPart(PartId.Parse("acme/sv-12"), out _));
        Assert.True(library.Catalog.TryGetPart(PartId.Parse("acme/ecu-12"), out _));

        // 5. A new project opens on page 1 in the company's frame; two fuses of 20 A, a relay coil and its contact, a lamp, the valve, a
        // switch; wired; a third fuse into a wire.
        app.NewProjectFolder = Path.Combine(app.Folder, "S9.dcad");
        WholeAppRun.Wait(shell.Session.NewProjectCommand.ExecuteAsync(null));
        WholeAppRun.Settle();
        var store = shell.Session.Store!;
        var pages = SchematicPages.For(shell.Host);
        var page = pages.Active!;
        var sheet = page.SheetId;
        Assert.Equal("acme/acme-a3", store.Current.Sheets[sheet].PlotFrameId);
        app.Look("new project");

        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        Click(page, 60, 80);
        Click(page, 60, 160);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/relay-coil"));
        Click(page, 120, 80); // K1, a device with no part yet (ADR 0023 §3)
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/contact-no"));
        var contactOptions = page.PlacementOptions!.Symbol!;
        contactOptions.SelectedDevice = contactOptions.DeviceChoices.Single(c => c.Adds && c.Label.StartsWith("K1", StringComparison.Ordinal)); // same tag, same device
        Click(page, 120, 160);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/lamp"));
        Click(page, 200, 80);
        app.Run("PLACEPART acme/sv-12");
        app.Look("placing a part");
        Click(page, 200, 160);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/switch-toggle"));
        Click(page, 280, 160);
        page.UseSelect();
        Assert.Equal(6, store.Current.Devices.Count); // F1, F2, K1, the lamp, the valve, S1
        Assert.Equal(7, store.Current.Sheets[sheet].Symbols.Count); // the relay twice

        var lamp = store.Current.Devices.Values.Single(d => d.Tag.StartsWith('E'));
        Wire(page, store, Device(store, "F1"), lamp);
        var valveDevice = store.Current.Devices.Values.Single(d => DeviceParts.MainId(d) == PartId.Parse("acme/sv-12"));
        Wire(page, store, Device(store, "F2"), valveDevice);
        Assert.Equal(2, store.Current.Wires.Count);

        var path = page.Scene.Items.OfType<WireRenderItem>().First().Points;
        var longest = Enumerable.Range(0, path.Count - 1).MaxBy(i => Math.Abs(path[i + 1].X - path[i].X) + Math.Abs(path[i + 1].Y - path[i].Y));
        var middle = new Point2((path[longest].X + path[longest + 1].X) / 2, (path[longest].Y + path[longest + 1].Y) / 2);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse"), "20");
        var at = PointerFor(page, middle);
        Click(page, at.X, at.Y);
        page.UseSelect();
        Assert.Equal(3, store.Current.Wires.Count);

        // 6. RETAG the page; F2 edits a tag and a value.
        app.Answer<RetagViewModel>(d =>
        {
            d.Scope = RetagScope.Page;
            d.RenumberCommand.Execute(null);
            Assert.Null(d.Error);
        });
        app.Run("RETAG");
        var fuse = Device(store, "F1");
        page.State.ReplaceSelection([EntityRef.Of(store.Current.Sheets[sheet].Symbols.Values.First(s => s.DeviceId == fuse.Id).Id)]);
        app.Run("EDITTEXT");
        var box = page.InPlaceEdit!;
        app.Look("edit in place");
        box.Fields[0].Text = "F10";
        box.Fields[2].Text = "15";
        Assert.True(box.Apply(), box.Error);
        Assert.Equal("15 A", DeviceProperties.Display(store.Current, library.Catalog, store.Current.Devices[fuse.Id])); // its function's value

        // 7. Assign a catalog fuse to F10; GENERICPARTS selects the devices that still have no part.
        shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(fuse.Id) });
        app.Answer<CatalogSelectionViewModel>(d =>
        {
            d.SelectedRow = d.Rows.First(r => r.Key is PartId { Value: "generic/ato-fuse-15a" });
            d.AcceptCommand.Execute(null);
        });
        app.Run("CHANGEPART"); // CR-55: the first part, and it fits - no pairing is asked
        WholeAppRun.Wait(app.Shown);
        Assert.Equal(PartId.Parse("generic/ato-fuse-15a"), DeviceParts.MainId(store.Current.Devices[fuse.Id]));
        app.Run("GENERICPARTS");
        Assert.DoesNotContain(fuse.Id, shell.Host.Selection.Devices);
        Assert.NotEmpty(shell.Host.Selection.Devices);

        // 8. Page 2 with a lamp, wired to the switch of page 1; a cover, a contents page and a device list.
        app.Answer<NewPageViewModel>(d =>
        {
            d.Description = "Lights";
            d.CreateCommand.Execute(null);
            Assert.Null(d.Error);
        });
        app.Run("NEWPAGE");
        WholeAppRun.Wait(app.Shown);
        var second = pages.Active!;
        Assert.NotEqual(sheet, second.SheetId);
        second.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/lamp"));
        Click(second, 120, 120);
        second.UseSelect();
        var farLamp = store.Current.Sheets[second.SheetId].Symbols.Values.Single().DeviceId;
        page = pages.Open(sheet)!;
        page.UseWire();
        var from = FreePin(page, store, Device(store, "S1"));
        page.PointerDown(from);
        page.PointerUp(from);
        page.PointerMove(new Point2(from.X + 30, from.Y));
        app.Run("OFFSHEET");
        shell.CommandLine.InputText = string.Empty;
        shell.CommandLine.SubmitCommand.Execute(null); // Enter: it goes on on another page
        second = pages.Open(second.SheetId)!;
        second.PointerDown(FreePin(second, store, store.Current.Devices[farLamp]));
        second.UseSelect();
        Assert.Equal(4, store.Current.Wires.Count);
        Assert.Contains(second.Scene.Items.OfType<CrossReferenceRenderItem>(), t => t.Text.StartsWith("1.", StringComparison.Ordinal));
        app.Look("second page");
        foreach (var generated in new[] { "NEWCOVER", "NEWCONTENTS", "NEWDEVICELIST" })
        {
            app.Run(generated);
            app.Look(generated);
        }

        Assert.Equal(5, store.Current.Sheets.Count);

        // 9. The valve gets a third pin in the library; the project takes it when asked, in one step.
        shell.Host.OpenView("library.part", PartEditorOpening.KeyOf("acme", PartId.Parse("acme/sv-12"))); // every field of it
        WholeAppRun.Settle();
        var valve = EditorOf(shell, "acme/sv-12");
        Assert.True(valve.Session.Apply(PinEdits.AddPins(valve.Pins[0].Port, ["3"])));
        valve.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(WholeAppRun.Wait(valve.SaveAsync()), Said(valve));
        WholeAppRun.Wait(library.ReloadAsync());
        app.Answer<UpdateFromLibraryViewModel>(d =>
        {
            Assert.Contains(d.Rows, r => r.Id == "acme/sv-12");
            d.UpdateCommand.Execute(null);
            Assert.Null(d.Error);
        });
        app.Run("UPDATEPARTS");
        WholeAppRun.Wait(app.Shown);
        int ValvePins() => PartPins.Fixed(store.Current.LocalParts[PartId.Parse("acme/sv-12")]).Count();
        Assert.Equal(3, ValvePins());
        app.Run("UNDO");
        Assert.Equal(2, ValvePins());
        app.Run("REDO");
        Assert.Equal(3, ValvePins());

        // 10. DRC: no error. 11. Revision A is released; a change after it is seen.
        app.Run("DRC");
        app.Look("DRC");
        Assert.DoesNotContain(shell.Drc.Issues, i => i.Issue.Severity == DrcSeverity.Error);
        app.Answer<ReleaseViewModel>(d =>
        {
            d.Author = "A. Nguyen";
            d.Text = "First issue";
            d.ReleaseCommand.Execute(null);
            Assert.Null(d.Failure);
        });
        app.Run("RELEASE");
        WholeAppRun.Wait(app.Shown);
        Assert.Equal("A", Assert.Single(store.Current.Revisions).Rev);
        Assert.All(store.Current.Wires.Values, w => Assert.True(w.NumberLocked));
        app.Look("released");

        // 12. The PDF of every page, the tables in Excel.
        var pdf = Path.Combine(app.Folder, "s9.pdf");
        app.AnswerAsync<ExportPdfViewModel>(async d =>
        {
            d.FilePath = pdf;
            d.OpenWhenDone = false;
            await d.ExportCommand.ExecuteAsync(null);
            Assert.Null(d.Error);
        });
        app.Run("EXPORTPDF");
        WholeAppRun.Wait(app.Shown);
        Assert.True(new FileInfo(pdf).Length > 0);
        app.AnswerAsync<ExportTablesViewModel>(async d =>
        {
            d.OpenWhenDone = false;
            await d.ExportCommand.ExecuteAsync(null);
            Assert.Null(d.Error);
        });
        app.Run("EXPORTTABLES");
        WholeAppRun.Wait(app.Shown);
        Assert.NotEmpty(Directory.GetFiles(app.Folder, "*.xlsx", SearchOption.AllDirectories));

        // 13. ACME as a package; the source removed, the package imported: the project still shows the same parts.
        var package = Path.Combine(app.Folder, "acme.dcadlib");
        app.Answer<ExportPackageViewModel>(d =>
        {
            using var output = File.Create(package);
            Assert.True(d.Export(output), d.Error);
        });
        app.Run("LIBEXPORT acme");
        Assert.True(library.RemoveSource("acme").Succeeded);
        Assert.True(DeviceParts.TryMain(store.Current, library.Catalog, store.Current.Devices[valveDevice.Id], out _)); // the project's own copy
        app.Answer<ImportPackageViewModel>(d =>
        {
            using var input = File.OpenRead(package);
            Assert.True(d.Load(input), d.Error);
            d.TargetFolder = Path.Combine(app.Folder, "acme-imported");
            d.ImportCommand.Execute(null);
            Assert.Null(d.Error);
        });
        app.Run("LIBIMPORT");
        WholeAppRun.Wait(library.ReloadAsync());
        Assert.True(library.Catalog.TryGetPart(PartId.Parse("acme/sv-12"), out _));
        Assert.Contains(library.PlotFrames, f => f.Id == "acme/acme-a3");

        // 14. Save, open again: identical.
        WholeAppRun.Wait(shell.Session.SaveProjectCommand.ExecuteAsync(null));
        var saved = ProjectFormat.Serialize(store.Current);
        WholeAppRun.Wait(shell.Session.OpenRecentCommand.ExecuteAsync(app.NewProjectFolder));
        WholeAppRun.Settle();
        Assert.NotSame(store, shell.Session.Store);
        Assert.Equal(saved, ProjectFormat.Serialize(shell.Session.Store!.Current));
        app.Look("opened again");
        app.ReadOutput("the whole run", 0);

        Assert.DoesNotContain(shell.CommandLine.Log.Lines, l => l.IsError);
        Assert.True(!app.Wrong.Any(), string.Join(Environment.NewLine, app.Wrong));
    }

    /// <summary>New component: ACME, a number, kept in ACME; saved.</summary>
    private static void Number(NewPartViewModel dialog, string number)
    {
        dialog.Maker = "ACME";
        dialog.PartNumber = number;
        dialog.SelectedTarget = dialog.Targets.Single(t => t.Value == "acme");
        Assert.True(dialog.SaveCommand.CanExecute(null), dialog.ToDo);
        dialog.SaveCommand.Execute(null);
        Assert.True(dialog.IsSaved, dialog.Error);
    }

    private static string Said(PartEditorViewModel editor) =>
        editor.Message + " | " + string.Join("; ", editor.Session.Checks.Select(c => $"{c.Severity}: {c.Message}"));

    private static Device Device(DocumentStore store, string tag) => store.Current.Devices.Values.Single(d => d.Tag == tag);

    private static Point2 FreePin(SheetEditorViewModel page, DocumentStore store, Device device) => page.Scene.Items.OfType<PinMarkerRenderItem>()
        .First(m => !m.Connected && store.Current.Sheets[page.SheetId].Symbols.TryGetValue(new SymbolInstanceId(m.Owner.Id), out var s) && s.DeviceId == device.Id).Position;

    /// <summary>A wire from the first free pin of <paramref name="from"/> to the first free pin of <paramref name="to"/>.</summary>
    private static void Wire(SheetEditorViewModel page, DocumentStore store, Device from, Device to)
    {
        var (a, b) = (FreePin(page, store, from), FreePin(page, store, to));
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
        return Assert.IsType<PartEditorViewModel>(((Control)content).DataContext);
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
}
