// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>SE-10, SE-11, SE-12: copy, cut, paste, paste multiple and duplicate.</summary>
public sealed class CopyPasteTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, SymbolInstanceId S1, SymbolInstanceId S2, WireId Wire);

    /// <summary>E1 and E2 on a page joined by wire 5 (E1.2 to E2.1), a third lamp E3 apart from them with a label and a text on the page.</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Paste", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2, e3) = (DeviceId.New(), DeviceId.New(), DeviceId.New());
        var (s1, s2, s3) = (SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Left" }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e3, Tag = "E3", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s3, DeviceId = e3, Position = new Point2(250, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
            new AddLabel(Page, new SignalLabel { Id = SignalLabelId.New(), SignalName = "HEADLAMP", Position = new Point2(100, 120), AttachedWireId = wire }),
            new AddText(Page, new TextNote { Id = TextNoteId.New(), Text = "note", Position = new Point2(50, 160) }),
        ])).Succeeded);
        shell.Session.Store = store;
        var editor = SchematicPages.For(shell.Host).Open(Page)!;
        return new Project(shell, store, editor, s1, s2, wire);
    }

    private static void Select(Project p, params SymbolInstanceId[] symbols) => p.Editor.State.ReplaceSelection(symbols.Select(s => EntityRef.Of(s)));

    private static IReadOnlyList<string> Tags(Project p) => [.. p.Store.Current.Devices.Values.Select(d => d.Tag).Order()];

    [AvaloniaFact]
    public void PastingTwoSymbolsAndTheirWire_MakesNewDevicesAndANewWire_NothingLinkedToTheOriginals()
    {
        var p = NewProject();
        Select(p, p.S1, p.S2);
        var copy = p.Editor.CopySelection()!;
        var steps = p.Store.UndoSteps.Count;

        Assert.True(p.Editor.PasteNow(copy, [new Point2(0, -50)]));

        var after = p.Store.Current;
        Assert.Equal(["E1", "E2", "E3", "E4", "E5"], Tags(p)); // the next free tags
        Assert.Equal(2, after.Wires.Count);
        var added = after.Wires.Values.Single(w => w.Id != p.Wire);
        Assert.Equal("6", added.Number);
        var original = after.Wires[p.Wire];
        Assert.NotEqual(original.A.Device, added.A.Device);
        Assert.NotEqual(original.B.Device, added.B.Device);
        Assert.Equal("X1", added.A.Port);
        Assert.Equal("2", added.A.Pin);
        var graphic = after.Sheets[Page].WireGraphics.Values.Single(g => g.WireId == added.Id);
        var ends = new[] { ((PinGraphicAnchor)graphic.Start).Symbol, ((PinGraphicAnchor)graphic.End).Symbol };
        Assert.DoesNotContain(p.S1, ends);
        Assert.DoesNotContain(p.S2, ends);
        Assert.All(ends, s => Assert.Equal(50, after.Sheets[Page].Symbols[s].Position.Y)); // 50 below the originals
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);

        p.Store.Undo();
        Assert.Equal(["E1", "E2", "E3"], Tags(p));
        Assert.Single(p.Store.Current.Wires);
    }

    [AvaloniaFact]
    public void PastingTwice_MakesTwoMoreCopies_AndLeavesTheCopySelected()
    {
        var p = NewProject();
        Select(p, p.S1, p.S2);
        var copy = p.Editor.CopySelection()!;

        Assert.True(p.Editor.PasteNow(copy, [new Point2(0, -50)]));
        Assert.True(p.Editor.PasteNow(copy, [new Point2(0, -100)]));

        Assert.Equal(["E1", "E2", "E3", "E4", "E5", "E6", "E7"], Tags(p));
        Assert.Equal(3, p.Store.Current.Wires.Count);
        Assert.Equal(2, p.Editor.SelectedSymbols.Count); // the last copy
    }

    [AvaloniaFact]
    public void PasteMultiple_MakesEveryCopyInOneStep_EachFurtherByTheOffset()
    {
        var p = NewProject();
        Select(p, p.S1);
        var copy = p.Editor.CopySelection()!;
        var steps = p.Store.UndoSteps.Count;

        Assert.True(p.Editor.PasteNow(copy, [new Point2(0, -20), new Point2(0, -40), new Point2(0, -60)]));

        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.Equal([100d, 80d, 60d, 40d], p.Store.Current.Sheets[Page].Symbols.Values.Where(s => s.Position.X == 50).Select(s => s.Position.Y).OrderByDescending(y => y));
    }

    [AvaloniaFact]
    public void ALabelAndATextAreCopied_AndALabelOfAWireLeftBehindLosesItsWire()
    {
        var p = NewProject();
        var sheet = p.Store.Current.Sheets[Page];
        var label = sheet.Labels.Keys.Single();
        var text = sheet.Texts.Keys.Single();
        p.Editor.State.ReplaceSelection([EntityRef.Of(label), EntityRef.Of(text)]);

        Assert.True(p.Editor.PasteNow(p.Editor.CopySelection()!, [new Point2(10, 0)]));

        var after = p.Store.Current.Sheets[Page];
        Assert.Equal(2, after.Labels.Count);
        Assert.Equal(2, after.Texts.Count);
        Assert.Null(after.Labels.Values.Single(l => l.Id != label).AttachedWireId); // its wire was not copied
    }

    [AvaloniaFact]
    public void Cut_PutsTheSelectionOnTheClipboard_AndDeletesIt()
    {
        var p = NewProject();
        Select(p, p.S1, p.S2);

        p.Shell.CommandLine.Invoke("CUT");

        Assert.Equal(["E3"], Tags(p));
        Assert.Empty(p.Store.Current.Wires);
        Assert.NotNull(SchematicPages.For(p.Shell.Host).Clipboard);

        p.Shell.CommandLine.Invoke("PASTE");
        Assert.IsType<PasteTool>(p.Editor.ActiveTool);
    }

    [AvaloniaFact]
    public void Cut_TakesOnlyWhatWentToTheClipboard_ASelectedWireItDidNotTakeStays()
    {
        var p = NewProject();
        var e3Symbol = p.Store.Current.Sheets[Page].Symbols.Values.Single(s => s.Position.X == 250).Id;
        // E3 alone is cut; the wire between E1 and E2 is selected too but is not part of what E3 takes.
        p.Editor.State.ReplaceSelection([EntityRef.Of(e3Symbol), EntityRef.Of(p.Wire)]);

        p.Shell.CommandLine.Invoke("CUT");

        Assert.True(p.Store.Current.Wires.ContainsKey(p.Wire));
        Assert.DoesNotContain("E3", Tags(p));
    }

    [AvaloniaFact]
    public void Duplicate_PastesTenMillimetresAway_SelectsTheCopy_AndKeepsTheClipboard()
    {
        var p = NewProject();
        Select(p, p.S1);

        p.Shell.CommandLine.Invoke("DUPLICATE");

        var copy = p.Editor.SelectedSymbols.Single();
        Assert.NotEqual(p.S1, copy);
        Assert.Equal(new Point2(60, 110), p.Store.Current.Sheets[Page].Symbols[copy].Position);
        Assert.Null(SchematicPages.For(p.Shell.Host).Clipboard);
        Assert.Contains("E4", Tags(p));
    }

    [AvaloniaFact]
    public void ThePasteTool_ShowsAGhostAtThePointer_PastesOnAClick_AndEscLeavesIt()
    {
        var p = NewProject();
        Select(p, p.S1, p.S2);
        p.Shell.CommandLine.Invoke("COPY");
        p.Shell.CommandLine.Invoke("PASTE");

        p.Editor.PointerMove(new Point2(100, 40));
        Assert.NotNull(p.Editor.State.Moving);
        Assert.Equal(2, p.Editor.State.Moving!.Symbols.Count);

        p.Editor.PointerDown(new Point2(100, 40));
        p.Editor.PointerUp(new Point2(100, 40));
        Assert.Equal(5, p.Store.Current.Devices.Count);
        Assert.IsType<PasteTool>(p.Editor.ActiveTool); // stays for the next copy

        p.Editor.Cancel();
        Assert.Null(p.Editor.State.Moving);
        Assert.IsNotType<PasteTool>(p.Editor.ActiveTool);
    }

    [AvaloniaFact]
    public void CtrlC_CtrlV_AndCtrlD_RunOnTheCanvas()
    {
        var p = NewProject();
        var window = new MainWindow { DataContext = p.Shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.GetVisualDescendants().OfType<CadCanvasControl>().First().Focus());
            Select(p, p.S1);

            window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control);
            Assert.NotNull(SchematicPages.For(p.Shell.Host).Clipboard);
            window.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
            Assert.IsType<PasteTool>(p.Editor.ActiveTool);
            p.Editor.Cancel();

            Select(p, p.S1);
            window.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.Control);
            Assert.Contains("E4", Tags(p));
        }
        finally
        {
            window.Close();
        }
    }
}
