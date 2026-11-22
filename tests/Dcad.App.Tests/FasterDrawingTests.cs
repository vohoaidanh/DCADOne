// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>S7 DP-01 Quick insert, DP-02 Repeat, DP-03 Edit in place.</summary>
public sealed class FasterDrawingTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, SymbolInstanceId S1, WireId Wire);

    /// <summary>E1 placed and wired (wire 5) to E2; F3 and F4 exist but are not placed.</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("S7e", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var (s1, s2) = (SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = e2, Tag = "E2", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = DeviceId.New(), Tag = "F3", PartId = TestParts.Fuse.Id }),
            new AddDevice(new Device { Id = DeviceId.New(), Tag = "F4", PartId = TestParts.Fuse.Id }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
        ])).Succeeded);
        shell.Session.Store = store;
        var editor = SchematicPages.For(shell.Host).Open(Page)!;
        return new Project(shell, store, editor, s1, wire);
    }

    [AvaloniaFact]
    public void QuickInsert_ListsDevicesNotPlacedFirst_ThenSymbolsAndParts_AndTakesOne()
    {
        var p = NewProject();
        p.Shell.CommandLine.Invoke("INSERT");
        var box = p.Editor.QuickInsert!;
        Assert.Empty(box.Rows); // nothing placed through it yet: no recent rows

        box.Text = "f";
        Assert.Equal(["F3", "F4"], box.Rows.TakeWhile(r => r.Kind == QuickInsertKind.Device).Select(r => r.Name));
        Assert.DoesNotContain(box.Rows, r => r.Kind == QuickInsertKind.Device && r.Name.StartsWith('E')); // placed

        box.Text = "lamp";
        Assert.Contains(box.Rows, r => r.Kind == QuickInsertKind.Part);
        Assert.True(box.Rows.Count <= QuickInsertViewModel.MaxRows);

        box.Text = "F4";
        box.Complete();
        Assert.Equal("F4", box.Text);
        Assert.True(box.Take());
        Assert.Null(p.Editor.QuickInsert);
        Assert.IsType<PlaceSymbolTool>(p.Editor.ActiveTool);
        Assert.Equal("PLACEDEVICE F4", p.Shell.CommandLine.LastCommand); // DP-02: Enter takes it again

        p.Shell.CommandLine.Invoke("INSERT");
        Assert.Equal("F4", p.Editor.QuickInsert!.Rows.Single().Name); // the recent placements
    }

    [AvaloniaFact]
    public void QuickInsert_Esc_LeavesTheRunningToolAsItWas()
    {
        var p = NewProject();
        p.Shell.CommandLine.Invoke("WIRE");
        var tool = p.Editor.ActiveTool;
        p.Shell.CommandLine.Invoke("INSERT");

        p.Editor.QuickInsert!.Close();

        Assert.Null(p.Editor.QuickInsert);
        Assert.Same(tool, p.Editor.ActiveTool);
    }

    [AvaloniaFact]
    public void Repeat_AfterAPartChosenOnce_TakesTheSamePartAgain()
    {
        var p = NewProject();
        SchematicPages.For(p.Shell.Host).PlacePart(TestParts.Lamp.Id);

        Assert.Equal($"PLACEPART {TestParts.Lamp.Id}", p.Shell.CommandLine.LastCommand);
    }

    /// <summary>Where to put the pointer so the symbol in hand lands with its pins' middle on <paramref name="target"/>.</summary>
    private static Point2 PointerFor(SheetEditorViewModel editor, Point2 target)
    {
        var probe = new Point2(200, 250);
        editor.PointerMove(probe);
        var pins = PinFacing.PinsOf(editor.State.Ghost!);
        var middle = new Point2(pins.Average(p => p.Position.X), pins.Average(p => p.Position.Y));
        return probe + (target - middle);
    }

    [AvaloniaFact]
    public void AFusePlacedOnAWire_GoesIntoIt_OneUndoBringsTheWireBack()
    {
        var p = NewProject();
        var path = p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.WireRenderItem>().Single().Points;
        var longest = Enumerable.Range(0, path.Count - 1).MaxBy(i => Math.Abs(path[i + 1].X - path[i].X) + Math.Abs(path[i + 1].Y - path[i].Y));
        var middle = new Point2((path[longest].X + path[longest + 1].X) / 2, (path[longest].Y + path[longest + 1].Y) / 2);
        var before = p.Store.Current.Wires.Values.Single();
        var fuse = p.Store.Current.Devices.Values.Single(d => d.Tag == "F3");
        p.Editor.UsePlaceDevice(fuse.Id);
        var at = PointerFor(p.Editor, middle);

        p.Editor.PointerMove(at);
        p.Editor.PointerDown(at);
        p.Editor.PointerUp(at);

        var wires = p.Store.Current.Wires.Values.ToList();
        Assert.Equal(2, wires.Count);
        Assert.All(wires, w => Assert.True(w.A.Device == fuse.Id || w.B.Device == fuse.Id));
        Assert.Contains(wires, w => w.Number == "5");
        Assert.Equal(2, p.Store.Current.Sheets[Page].WireGraphics.Count);

        p.Store.Undo(); // the placement and the cut are one step
        Assert.Equal(before, p.Store.Current.Wires.Values.Single());
        Assert.DoesNotContain(p.Store.Current.Sheets[Page].Symbols.Values, s => s.DeviceId == fuse.Id);
    }

    [AvaloniaFact]
    public void WithConnectFacingPins_ALampPlacedFacingAFreePin_IsWiredInTheSameStep()
    {
        var p = NewProject();
        SchematicPages.For(p.Shell.Host).Settings.AutoConnect = true;
        var e2 = p.Store.Current.Sheets[Page].Symbols.Values.Single(s => s.Id != p.S1);
        var free = p.Editor.Scene.ItemsOf(EntityRef.Of(e2.Id)).OfType<Dcad.Canvas.Rendering.PinMarkerRenderItem>().Single(m => !m.Connected);
        var lamp = p.Store.Current.Devices.Values.Single(d => d.Tag == "F4");
        p.Editor.UsePlaceDevice(lamp.Id);
        p.Editor.PointerMove(new Point2(200, 250));
        var pins = PinFacing.PinsOf(p.Editor.State.Ghost!);
        var away = Dcad.Canvas.Routing.WireRouter.Vector(free.Direction);
        var facing = pins.First(pin => Dcad.Canvas.Routing.WireRouter.Vector(pin.Leaving) == new Point2(-away.X, -away.Y));
        var at = new Point2(200, 250) + (free.Position + new Point2(away.X * 20, away.Y * 20) - facing.Position);
        var steps = p.Store.UndoSteps.Count;

        p.Editor.PointerMove(at);
        Assert.NotNull(p.Editor.State.ToolPreviews); // the dashed preview before the click
        p.Editor.PointerDown(at);
        p.Editor.PointerUp(at);

        Assert.Contains(p.Store.Current.Wires.Values, w => (w.A.Device == lamp.Id || w.B.Device == lamp.Id) && (w.A.Device == e2.DeviceId || w.B.Device == e2.DeviceId));
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public void Retag_FollowsTheReadingOrder_SkipsATakenNumber_KeepsPrefixes_OneUndo()
    {
        var store = new DocumentStore(ProjectDocument.Create("Retag", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var page = SheetId.New();
        var ids = Enumerable.Range(0, 4).Select(_ => DeviceId.New()).ToArray();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = page, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = ids[0], Tag = "K7", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = ids[1], Tag = "K3", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = ids[2], Tag = "F12", PartId = TestParts.Fuse.Id }),
            new AddDevice(new Device { Id = ids[3], Tag = "K2", PartId = TestParts.Lamp.Id }), // not chosen: K2 stays taken
            new PlaceSymbol(page, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = ids[0], Position = new Point2(50, 200) }),
            new PlaceSymbol(page, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = ids[1], Position = new Point2(150, 100) }),
            new PlaceSymbol(page, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = ids[2], Position = new Point2(100, 100) }),
        ])).Succeeded);
        var chosen = ids[..3];

        var byColumn = Dcad.Modules.Schematic.Devices.Retag.Plan(store.Current, chosen, Dcad.Modules.Schematic.Devices.RetagOrder.LeftToRight, 1);
        Assert.Equal([("K7", "K1"), ("K3", "K3"), ("F12", "F1")], Expect(byColumn, store, chosen)); // K2 skipped: K7 at x 50 first, then K3
        var byRow = Dcad.Modules.Schematic.Devices.Retag.Plan(store.Current, chosen, Dcad.Modules.Schematic.Devices.RetagOrder.TopToBottom, 1);
        Assert.Equal([("K7", "K3"), ("K3", "K1"), ("F12", "F1")], Expect(byRow, store, chosen));

        var before = store.Current.Devices;
        var vm = new Dcad.Modules.Schematic.Devices.RetagViewModel(store, chosen, page, (_, _) => { }) { OrderIndex = 1 };
        vm.RenumberCommand.Execute(null);
        Assert.Equal("K1", store.Current.Devices[ids[1]].Tag);
        Assert.Equal("K3", store.Current.Devices[ids[0]].Tag); // K3 and K7 swapped through temporary tags
        store.Undo();
        Assert.Equal(before, store.Current.Devices);

        static IEnumerable<(string, string)> Expect(IReadOnlyList<Dcad.Modules.Schematic.Devices.RetagChange> plan, DocumentStore store, DeviceId[] ids) =>
            ids.Select(id => (store.Current.Devices[id].Tag, plan.FirstOrDefault(c => c.Device == id)?.To ?? store.Current.Devices[id].Tag));
    }

    [AvaloniaFact]
    public void CtrlAtTheEndOfADrag_Duplicates_TheOriginalStays()
    {
        var p = NewProject();
        var body = p.Editor.Scene.ItemsOf(EntityRef.Of(p.S1)).OfType<Dcad.Canvas.Rendering.SymbolRefRenderItem>().Single().Bounds;
        var grab = new Point2((body.MinX + body.MaxX) / 2, (body.MinY + body.MaxY) / 2);
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        var devices = p.Store.Current.Devices.Count;

        p.Editor.PointerDown(grab);
        p.Editor.PointerMove(grab + new Point2(0, 60));
        p.Editor.PointerUp(grab + new Point2(0, 60), ToolModifiers.Ctrl);

        Assert.Equal(devices + 1, p.Store.Current.Devices.Count);
        Assert.Equal(new Point2(50, 100), p.Store.Current.Sheets[Page].Symbols[p.S1].Position); // not moved
    }

    [AvaloniaFact]
    public void ChainWires_TheNextWireStartsWhereOneEnded()
    {
        var p = NewProject();
        SchematicPages.For(p.Shell.Host).Settings.WireChain = true;
        var free = p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.PinMarkerRenderItem>().Where(m => !m.Connected).ToList();
        Assert.Equal(2, free.Count); // E1.1 and E2.2
        p.Editor.UseWire();

        p.Editor.PointerDown(free[0].Position);
        p.Editor.PointerUp(free[0].Position);
        p.Editor.PointerMove(free[1].Position);
        p.Editor.PointerDown(free[1].Position);
        p.Editor.PointerUp(free[1].Position);

        Assert.Equal(2, p.Store.Current.Wires.Count);
        Assert.True(p.Editor.ActiveTool is WireTool { IsRouting: true }); // the rubber band from the end of the last wire
    }

    [AvaloniaFact]
    public void EditInPlace_ASymbol_TagAndDescription_OneStep()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        var steps = p.Store.UndoSteps.Count;

        p.Shell.CommandLine.Invoke("EDITTEXT"); // F2
        var box = p.Editor.InPlaceEdit!;
        box.Fields[0].Text = "H1";
        box.Fields[1].Text = "Left headlamp";
        Assert.True(box.Apply());

        var device = p.Store.Current.Devices.Values.Single(d => d.Tag == "H1");
        Assert.Equal("Left headlamp", device.Description);
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.Null(p.Editor.InPlaceEdit);
    }

    [AvaloniaFact]
    public void ARightClickOnASymbolText_TurnsOrHidesThatTextAlone_EachOneStep()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        Point2 OnTag()
        {
            var tag = p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>().Single(t => t.Owner == EntityRef.Of(p.S1) && t.Field == TextField.Tag);
            return new Point2((tag.Bounds.MinX + tag.Bounds.MaxX) / 2, (tag.Bounds.MinY + tag.Bounds.MaxY) / 2);
        }

        p.Editor.ContextPoint = OnTag();
        Assert.Contains(PageContextMenu.Entries(p.Shell.Host, p.Editor), e => e.CommandLine == "TURNTEXT");
        p.Shell.CommandLine.Invoke("TURNTEXT");
        Assert.True(p.Store.Current.Sheets[Page].Symbols[p.S1].Texts[TextField.Tag].Rotation == Rotation.R90);

        p.Editor.ContextPoint = OnTag();
        p.Shell.CommandLine.Invoke("HIDETEXT");
        Assert.False(p.Store.Current.Sheets[Page].Symbols[p.S1].Texts[TextField.Tag].Shown);
        Assert.DoesNotContain(p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>(), t => t.Owner == EntityRef.Of(p.S1) && t.Field == TextField.Tag);

        p.Store.Undo();
        Assert.Null(p.Store.Current.Sheets[Page].Symbols[p.S1].Texts[TextField.Tag].Shown);
    }

    [AvaloniaFact]
    public void CR22_TextProperties_StylesTurnsAndMovesTheText_OrEveryTextOfItsKind_InOneStep()
    {
        var p = NewProject();
        var texts = () => p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>().Where(t => t.Owner == EntityRef.Of(p.S1)).ToList();
        var tag = texts().Single(t => t.Field == TextField.Tag);
        var input = p.Editor.TextPropertiesAt(tag.Bounds.Centre)!;
        Assert.Equal((tag.Text, SchematicStrings.TextSourceDefault, Point2.Origin), (input.Text, input.Source, input.Offset));
        var dialog = new TextStyleViewModel(input);
        Assert.Equal(3, dialog.Scopes.Count); // a symbol has one tag: no "on the symbol"
        Assert.Single(dialog.PreviewScene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>());

        dialog.HeightText = "0,1";
        dialog.AcceptCommand.Execute(null);
        Assert.NotNull(dialog.Error);
        Assert.Null(dialog.Result);

        dialog.HeightText = "5";
        dialog.Colors.Single(c => c.Rgb == 0xC00000).Choose.Execute(null);
        dialog.Bold = true;
        dialog.Mask = true;
        dialog.FontIndex = 3;
        dialog.RotationIndex = 2;
        dialog.OffsetXText = "4";
        var previewed = dialog.PreviewScene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>().Single();
        Assert.Equal((5.0, true, TextFonts.JetBrainsMono), (previewed.HeightMm, previewed.Mask, previewed.Font));
        dialog.AcceptCommand.Execute(null);
        var (change, scope, offset) = dialog.Result!.Value;
        Assert.Equal(TextScope.Text, scope);
        Assert.True(p.Editor.ApplyTextProperties(tag.Bounds.Centre, change, scope, offset));

        var own = p.Store.Current.Sheets[Page].Symbols[p.S1].Texts[TextField.Tag];
        Assert.Equal(new TextStyle { HeightMm = 5, Color = 0xC00000, Bold = true, Mask = true, Font = TextFonts.JetBrainsMono }, own.Style);
        Assert.Equal(Rotation.R180, own.Rotation);
        var moved = texts().Single(t => t.Field == TextField.Tag);
        Assert.Equal(4, p.Editor.TextPropertiesAt(moved.Bounds.Centre)!.Offset.X, 2);
        Assert.Equal(SchematicStrings.TextSourceOwn, p.Editor.TextPropertiesAt(moved.Bounds.Centre)!.Source);

        // Every pin number of the symbol, then the project's look of them, each one step.
        var pin = texts().First(t => t.Kind == Dcad.Canvas.Rendering.SymbolTextKind.PinNumber);
        var steps = p.Store.UndoSteps.Count;
        Assert.True(p.Editor.ApplyTextProperties(pin.Bounds.Centre, new SymbolTextEdit(new TextStyle { Italic = true }, Rotation.R0, SymbolTextMembers.Italic), TextScope.Symbol));
        Assert.All(texts().Where(t => t.Kind == Dcad.Canvas.Rendering.SymbolTextKind.PinNumber), t => Assert.True(t.Italic));
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.True(p.Editor.ApplyTextProperties(pin.Bounds.Centre, new SymbolTextEdit(new TextStyle { Frame = true }, Rotation.R90, SymbolTextMembers.Frame), TextScope.Project));
        Assert.Equal(new TextStyle { Frame = true }, p.Store.Current.Settings.Drawing.TextStyles[TextField.KindPinNumber]);
        Assert.All(texts().Where(t => t.Kind == Dcad.Canvas.Rendering.SymbolTextKind.PinNumber), t => Assert.True(t.Frame));

        // Reset to default: the tag's own look, direction and place go.
        moved = texts().Single(t => t.Field == TextField.Tag);
        Assert.True(p.Editor.ApplyTextProperties(moved.Bounds.Centre, SymbolTextEdit.Reset, TextScope.Text));
        Assert.False(p.Store.Current.Sheets[Page].Symbols[p.S1].Texts.ContainsKey(TextField.Tag)); // nothing of its own left
    }

    [AvaloniaFact]
    public void CR22_R_TurnsAPickedText_NotItsSymbol()
    {
        var p = NewProject();
        var tag = p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>().Single(t => t.Owner == EntityRef.Of(p.S1) && t.Field == TextField.Tag);
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        p.Editor.State.PickedText = new Dcad.Canvas.Interaction.TextPick(EntityRef.Of(p.S1), TextField.Tag);
        var symbolTurned = p.Store.Current.Sheets[Page].Symbols[p.S1].Rotation;

        Assert.True(p.Editor.RotateSelection());

        Assert.Equal(Rotation.R90, p.Store.Current.Sheets[Page].Symbols[p.S1].Texts[TextField.Tag].Rotation);
        Assert.Equal(symbolTurned, p.Store.Current.Sheets[Page].Symbols[p.S1].Rotation);
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]); // a new selection picks no text: R turns the symbol again
        Assert.True(p.Editor.RotateSelection());
        Assert.NotEqual(symbolTurned, p.Store.Current.Sheets[Page].Symbols[p.S1].Rotation);
        Assert.NotNull(tag);
    }

    [AvaloniaFact]
    public void EditInPlace_AWireNumber_ARefusedValueKeepsTheBoxOpen()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Wire)]);
        p.Shell.CommandLine.Invoke("EDITTEXT");
        var box = p.Editor.InPlaceEdit!;

        box.Fields[0].Text = string.Empty;
        Assert.False(box.Apply());
        Assert.Equal(SchematicStrings.InPlaceEmpty, box.Error);
        Assert.Same(box, p.Editor.InPlaceEdit);

        box.Fields[0].Text = "12";
        Assert.True(box.Apply());
        Assert.Equal("12", p.Store.Current.Wires[p.Wire].Number);
    }
}
