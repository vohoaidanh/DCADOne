// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Wires;

namespace Dcad.App.Tests;

/// <summary>S7 DP-G3: the leftovers of U3 - mirror top to bottom, the padlock and read-only place of a locked symbol, the
/// Find results tab, the Find and replace and Paste multiple dialogs, paste keeping a copied load, a highlighted net's
/// pins ringed, wires not drawn listed and ringed.</summary>
public sealed class DrawingLeftoversTests
{
    private static readonly SheetId Page = SheetId.New();
    private static readonly SheetId Page2 = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, SymbolInstanceId S1, SymbolInstanceId S2, WireId Wire, DeviceId E1, DeviceId E2);

    /// <summary>E1 and E2 joined by wire 5 on page 1 ("HEADLAMP" label and a "headlamp relay" text), page 2 empty.</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("S7c", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var (s1, s2) = (SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddSheet(new Sheet { Id = Page2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD", SignalName = "HEADLAMP" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
            new AddLabel(Page, new SignalLabel { Id = SignalLabelId.New(), SignalName = "HEADLAMP", Position = new Point2(100, 120), AttachedWireId = wire }),
            new AddText(Page, new TextNote { Id = TextNoteId.New(), Text = "headlamp relay", Position = new Point2(50, 160) }),
        ])).Succeeded);
        shell.Session.Store = store;
        var editor = SchematicPages.For(shell.Host).Open(Page)!;
        return new Project(shell, store, editor, s1, s2, wire, e1, e2);
    }

    private static void Type(MainWindowViewModel shell, string line)
    {
        shell.CommandLine.InputText = line;
        shell.CommandLine.SubmitCommand.Execute(null);
    }

    [AvaloniaFact]
    public void ShiftM_MirrorsTopToBottom_InOneStep()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        var steps = p.Store.UndoSteps.Count;

        Assert.True(p.Editor.MirrorSelectionTopBottom());

        var symbol = p.Store.Current.Sheets[Page].Symbols[p.S1];
        Assert.Equal((true, Rotation.R180), (symbol.Mirrored, symbol.Rotation)); // a left-right mirror turned half way
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public void ALockedSymbol_ShowsAPadlock_AndItsPlaceIsReadOnly()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        p.Shell.CommandLine.Invoke("LOCK");

        Assert.True(p.Editor.Scene.ItemsOf(EntityRef.Of(p.S1)).OfType<SymbolRefRenderItem>().Single().Locked);
        var x = p.Shell.Properties.Sections.SelectMany(s => s.Fields).Single(f => f.Label.StartsWith('X'));
        Assert.Contains("🔒", x.Label, StringComparison.Ordinal);
        Assert.True(x.IsReadOnly);
    }

    [AvaloniaFact]
    public void Find_ListsEveryMatch_InTheFindResultsTab_AndAClickShowsALabel()
    {
        var p = NewProject();
        p.Shell.CommandLine.Invoke("FIND");
        Type(p.Shell, "headlamp");

        var results = SchematicPages.For(p.Shell.Host).FindResults;
        Assert.Equal([EntityKind.Wire, EntityKind.Label, EntityKind.Text], results.Rows.Select(r => r.Hit.Kind));
        Assert.True(p.Shell.Output.IsOpen);

        p.Editor.State.ReplaceSelection([]);
        results.Rows.Single(r => r.Hit.Kind == EntityKind.Label).Show.Execute(null);
        Assert.Equal([EntityKind.Label], p.Editor.State.Selected.Select(o => o.Kind));
    }

    [AvaloniaFact]
    public void FindAndReplace_ListsTheChanges_ByScopeAndCase_AndReplacesTheTickedOnes()
    {
        var p = NewProject();
        var dialog = new ReplaceViewModel(p.Shell.Host, Page, "headlamp") { ReplaceWith = "beam" };
        Assert.Equal(3, dialog.Rows.Count); // the wire's signal name, the label, the text

        dialog.MatchCase = true;
        Assert.Single(dialog.Rows); // only "headlamp relay" is lower case
        dialog.MatchCase = false;
        dialog.Rows[0].IsChecked = false; // keep the wire's signal name
        var steps = p.Store.UndoSteps.Count;

        dialog.ReplaceSelectedCommand.Execute(null);

        Assert.Equal("HEADLAMP", p.Store.Current.Wires[p.Wire].SignalName);
        Assert.Equal("beam", p.Store.Current.Sheets[Page].Labels.Values.Single().SignalName);
        Assert.Equal("beam relay", p.Store.Current.Sheets[Page].Texts.Values.Single().Text);
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public void PasteMultiple_MakesTheCopies_OneStep()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        var clipboard = p.Editor.CopySelection()!;
        var dialog = new PasteMultipleViewModel(p.Editor, clipboard) { Count = 3, DeltaX = 0, DeltaY = 30 };
        Assert.Equal(SchematicStrings.Format(SchematicStrings.PasteMultiplePreview, 3), dialog.Preview);
        var steps = p.Store.UndoSteps.Count;

        dialog.PasteCommand.Execute(null);

        Assert.Equal(5, p.Store.Current.Devices.Count);
        Assert.Equal([100.0, 130, 160, 190], p.Store.Current.Sheets[Page].Symbols.Values.Where(s => s.Position.X == 50).Select(s => s.Position.Y).Order());
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public void Paste_KeepsTheLoadOfACopiedOutput_WhenTheLoadIsCopiedToo()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1), EntityRef.Of(p.S2)]);
        var copied = p.Editor.CopySelection()!;
        // ADR 0023 §8: an output's load is its function's.
        var output = new DeviceFunction { Type = FunctionTypes.BlackBox, Points = ValueDictionary.Create([KeyValuePair.Create("1", new LocalPinRef("X1", "1"))]), Load = p.E2 };
        var clipboard = copied with
        {
            Symbols = [.. copied.Symbols.Select(s => s.Device.Id == p.E1
                ? s with { Device = s.Device with { Functions = ValueDictionary.Create([KeyValuePair.Create("out", output)]) } }
                : s)],
        };

        var paste = (Transaction)clipboard.Paste(p.Store.Current, TestParts.Catalog, Page, new Point2(0, 50)).Command;

        var added = paste.Commands.OfType<AddDevice>().Select(a => a.Device).ToList();
        var load = added.Single(d => d.Functions.ContainsKey("out")).Functions["out"].Load;
        Assert.Contains(load!.Value, added.Select(d => d.Id)); // the copy of E2, not E2

        var alone = copied with { Symbols = [.. clipboard.Symbols.Where(s => s.Device.Id == p.E1)], Wires = [] };
        var pastedAlone = (Transaction)alone.Paste(p.Store.Current, TestParts.Catalog, Page, new Point2(0, 50)).Command;
        Assert.Null(pastedAlone.Commands.OfType<AddDevice>().Single().Device.Functions["out"].Load); // its load was not copied
    }

    [AvaloniaFact]
    public void HighlightNet_RingsThePinsOfTheNet()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Wire)]);

        p.Shell.CommandLine.Invoke("HIGHLIGHTNET");

        Assert.Equal(2, p.Editor.State.RingedPins.Count);
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        Assert.Empty(p.Editor.State.RingedPins); // the selection changed
    }

    [AvaloniaFact]
    public void AWireNotDrawn_IsListed_AndItsPinsGetTheGreyRing()
    {
        var p = NewProject();
        var undrawn = WireId.New();
        Assert.True(p.Store.Execute(new AddWire(new Wire { Id = undrawn, Number = "6", A = new PinRef(p.E1, "X1", "1"), B = new PinRef(p.E2, "X1", "2"), CsaMm2 = 0.5, Color = "BK" })).Succeeded);

        var table = new WireListViewModel(p.Shell.Host);
        Assert.Equal(["✓", "—"], table.Rows.Select(r => r.DrawnGlyph));
        table.OnlyNotDrawn = true;
        Assert.Equal(["6"], table.Rows.Select(r => r.Number));

        var pin = p.Editor.Scene.ItemsOf(EntityRef.Of(p.S1)).OfType<PinMarkerRenderItem>().Single(m => m.Pin.Pin == "1");
        Assert.True(pin.Connected && !pin.DrawnHere);
        Assert.Contains(SchematicStrings.PinWiredNotDrawn, p.Editor.TooltipAt(pin.Position), StringComparison.Ordinal);
    }
}
