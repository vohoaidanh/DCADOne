// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>M5-T7: the sheet editor host - tool routing, snapping, one-shot tools and selection operations.</summary>
public sealed class SheetEditorViewModelTests
{
    private static readonly SheetId Sheet1 = SheetId.New();

    private sealed record Setup(DocumentStore Store, SheetEditorViewModel Editor, DeviceId Lamp1, DeviceId Lamp2);

    private static Setup NewSetup()
    {
        var context = new CommandContext(TestParts.Catalog);
        var lamp1 = DeviceId.New();
        var lamp2 = DeviceId.New();
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(new Device { Id = lamp1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = lamp2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddSheet(new Sheet { Id = Sheet1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
        })
        {
            var result = command.Apply(document, context);
            Assert.True(result.Succeeded, result.ToString());
            document = result.Document;
        }

        var store = new DocumentStore(document, context);
        var editor = new SheetEditorViewModel(store, Sheet1, new WireDefaults());
        editor.ApplyModes(snapToGrid: false, snapToObjects: true, ortho: false);
        return new Setup(store, editor, lamp1, lamp2);
    }

    private static Point2 PinPosition(SheetEditorViewModel editor, DeviceId device, string pin)
    {
        var symbols = editor.Sheet!.Symbols.Values.Where(s => s.DeviceId == device).Select(s => EntityRef.Of(s.Id)).ToHashSet();
        return editor.Scene.Items.OfType<PinMarkerRenderItem>().First(p => symbols.Contains(p.Owner) && p.Pin.Pin == pin).Position;
    }

    private static void Place(SheetEditorViewModel editor, DeviceId device, Point2 at)
    {
        editor.UsePlaceDevice(device);
        editor.PointerDown(at);
        editor.PointerUp(at);
    }

    [Fact]
    public void AHiddenSheet_DefersItsRebuild_UntilShownOrRead()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.IsShown = false;
        var rebuilds = 0;
        s.Editor.PropertyChanged += (_, e) => rebuilds += e.PropertyName == nameof(SheetEditorViewModel.Scene) ? 1 : 0;

        s.Store.Undo();
        s.Store.Redo();
        s.Store.Undo();

        Assert.Equal(0, rebuilds); // three edits, no scene built while hidden
        Assert.Empty(s.Editor.Sheet!.Symbols); // the sheet itself is current

        s.Editor.IsShown = true;

        Assert.Equal(1, rebuilds);
        Assert.Empty(s.Editor.Scene.Items.OfType<PinMarkerRenderItem>());
    }

    [Fact]
    public void AHiddenSheetsScene_IsCurrent_WhenRead()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.IsShown = false;

        s.Store.Undo();

        Assert.Empty(s.Editor.Scene.Items.OfType<PinMarkerRenderItem>());
    }

    [Fact]
    public void AHiddenSheet_RebuildsItsScene_WhenACommandNeedsIt()
    {
        var s = NewSetup();
        s.Editor.IsShown = false;
        Place(s.Editor, s.Lamp1, new Point2(50, 100)); // the tool reads the (stale) scene: it is rebuilt first

        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));

        Assert.True(s.Editor.IsSelectedAt(new Point2(50, 100)));
    }

    [Fact]
    public void AHiddenSheet_NeverReportsASymbolDeletedMeanwhile_AsSelected()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));
        Assert.Single(s.Editor.SelectedSymbols);
        s.Editor.IsShown = false;

        s.Store.Undo(); // the symbol is gone while the sheet is hidden

        Assert.Empty(s.Editor.SelectedSymbols);
        Assert.False(s.Editor.DeleteSelection(withDevices: false));
    }

    [Fact]
    public void PlaceDevice_PlacesOneSymbol_ThenReturnsToSelect()
    {
        var s = NewSetup();

        Place(s.Editor, s.Lamp1, new Point2(50, 100));

        var symbol = Assert.Single(s.Store.Current.Sheets[Sheet1].Symbols.Values);
        Assert.Equal(s.Lamp1, symbol.DeviceId);
        Assert.Equal(new Point2(50, 100), symbol.Position);
        Assert.Equal("SELECT", s.Editor.ActiveToolName);
        Assert.Single(s.Editor.Scene.Items.OfType<PinMarkerRenderItem>(), p => p.Pin.Pin == "1");
    }

    [Fact]
    public void WireTool_PinToPin_AddsTheWireAndItsDrawing_AsOneUndoStep()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        var before = s.Store.Current;

        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));

        var wire = Assert.Single(s.Store.Current.Wires.Values);
        Assert.Equal(new PinRef(s.Lamp1, "X1", "1"), wire.A);
        Assert.Equal(new PinRef(s.Lamp2, "X1", "1"), wire.B);
        Assert.Equal("1", wire.Number);
        Assert.Single(s.Store.Current.Sheets[Sheet1].WireGraphics);
        Assert.Equal("WIRE", s.Editor.ActiveToolName); // WIRE stays active for the next wire

        s.Store.Undo();
        Assert.Equal(before, s.Store.Current);
    }

    [Fact]
    public void AnUndo_AbortsAWireBeingDrawn_ButTheToolStaysForTheNextOne()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var messages = new List<EditorMessage>();
        s.Editor.Message += (_, message) => messages.Add(message);
        var target = PinPosition(s.Editor, s.Lamp2, "1");
        var other = PinPosition(s.Editor, s.Lamp2, "2");
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));

        s.Store.Undo(); // the symbol the wire started from is gone

        Assert.Equal("WIRE", s.Editor.ActiveToolName);
        Assert.Null(s.Editor.State.ToolPreview);
        s.Editor.PointerDown(target); // starts a new wire instead of ending the old one
        Assert.Empty(s.Store.Current.Wires);
        Assert.Empty(messages);

        s.Editor.PointerDown(other);
        Assert.Single(s.Store.Current.Wires);
    }

    [Fact]
    public void AnUndo_DisarmsAOneShotTool_WhoseDeviceMayBeGone()
    {
        var s = NewSetup();
        var added = DeviceId.New();
        Assert.True(s.Store.Execute(new AddDevice(new Device { Id = added, Tag = "E3", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        var messages = new List<EditorMessage>();
        s.Editor.Message += (_, message) => messages.Add(message);
        s.Editor.UsePlaceDevice(added);

        s.Store.Undo(); // the device being placed is gone

        Assert.Equal("SELECT", s.Editor.ActiveToolName);
        Assert.Contains("E3", Assert.Single(messages).Text, StringComparison.Ordinal); // it says why, once
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));
        Assert.Single(messages);
    }

    [Fact]
    public void AnUndo_KeepsThePlaceTool_WhenItsDeviceStays()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UsePlaceDevice(s.Lamp2);

        s.Store.Undo(); // lamp 1's symbol goes; lamp 2 is still in hand

        Assert.Equal("PLACEDEVICE", s.Editor.ActiveToolName);
    }

    [Fact]
    public void AGhost_FollowsThePointer_OnTheGrid_AndGoesWithTheTool()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: true, ortho: false);
        s.Editor.UsePlaceDevice(s.Lamp1);

        s.Editor.PointerMove(new Point2(51, 99));
        var ghost = s.Editor.State.Ghost;
        Assert.NotNull(ghost);
        Assert.Equal(0, ghost.Position.X % 2.5, 6);
        Assert.True(s.Editor.PlacementRotate());
        Assert.Equal(Rotation.R90, s.Editor.State.Ghost!.Rotation);
        Assert.True(s.Editor.PlacementMirror());

        s.Editor.Cancel();

        Assert.Null(s.Editor.State.Ghost);
        Assert.False(s.Editor.PlacementRotate());
    }

    [Fact]
    public void AClick_SaysWhichDeviceItPlaced_ArmingAloneDoesNot()
    {
        var s = NewSetup();
        var placed = new List<DeviceId>();
        s.Editor.DevicePlaced += (_, device) => placed.Add(device);

        s.Editor.UsePlaceDevice(s.Lamp1);
        s.Editor.Cancel();
        Assert.Empty(placed);

        Place(s.Editor, s.Lamp2, new Point2(50, 100));
        Assert.Equal([s.Lamp2], placed);
    }

    [Fact]
    public void AGhostHidden_StaysHidden_UntilThePointerMoves()
    {
        var s = NewSetup();
        s.Editor.UsePlaceDevice(s.Lamp1);
        s.Editor.PointerMove(new Point2(50, 100));

        s.Editor.PointerExited();
        Assert.True(s.Editor.PlacementRotate());

        Assert.Null(s.Editor.State.Ghost); // a key does not bring it back where the pointer no longer is
        s.Editor.PointerMove(new Point2(60, 100));
        Assert.Equal(Rotation.R90, s.Editor.State.Ghost!.Rotation); // the turn was kept
    }

    [Fact]
    public void AZoomWindow_HidesTheGhost_AndGivesTheToolBack()
    {
        var s = NewSetup();
        s.Editor.UsePlaceDevice(s.Lamp1);
        s.Editor.PointerMove(new Point2(50, 100));

        s.Editor.UseZoomWindow();
        Assert.Null(s.Editor.State.Ghost);

        s.Editor.Cancel();
        Assert.Equal("PLACEDEVICE", s.Editor.ActiveToolName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADeviceGone_EndsThePlaceTool_BehindAZoomWindow(bool byUndo)
    {
        var s = NewSetup();
        var added = DeviceId.New();
        Assert.True(s.Store.Execute(new AddDevice(new Device { Id = added, Tag = "E3", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        var messages = new List<EditorMessage>();
        s.Editor.Message += (_, message) => messages.Add(message);
        s.Editor.UsePlaceDevice(added);
        s.Editor.UseZoomWindow();

        if (byUndo)
        {
            s.Store.Undo();
        }
        else
        {
            Assert.True(s.Store.Execute(new DeleteDevice(added)).Succeeded);
        }

        s.Editor.Cancel();
        Assert.Equal("SELECT", s.Editor.ActiveToolName);
        Assert.Contains("E3", Assert.Single(messages).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithNoRoleNamed_ThePlaceToolTakesTheFirstNotPlaced()
    {
        var (relay, drawings) = TestDrawings.WithRoles(
            TestParts.Relay with { Id = PartId.Parse("test/split-relay") },
            ("coil", [new LinePrimitive(new Point2(0, 0), new Point2(5, 0))]),
            ("contact", [new LinePrimitive(new Point2(0, 0), new Point2(0, 5))]));
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        var store = new DocumentStore(document, new CommandContext(new InMemoryPartCatalog([relay], drawings)));
        var k1 = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(relay.Id) })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = Sheet1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var editor = new SheetEditorViewModel(store, Sheet1, new WireDefaults());

        Place(editor, k1, new Point2(50, 100));
        Place(editor, k1, new Point2(100, 100));
        Place(editor, k1, new Point2(150, 100)); // both placed: nothing left (ADR 0023 §3: a function is drawn once)

        Assert.Equal(["coil", "contact"], store.Current.Sheets[Sheet1].Symbols.Values.OrderBy(s => s.Position.X).Select(s => s.Function));
    }

    [Fact]
    public void AnUndo_DropsASecondWireWaitingForItsAnswer_AndSaysSo()
    {
        var (s, _) = WithASecondWireOnAPin();
        var messages = new List<EditorMessage>();
        s.Editor.Message += (_, message) => messages.Add(message);

        s.Store.Undo(); // the first wire

        Assert.Empty(s.Store.Current.Wires);
        Assert.Equal(SchematicStrings.WireCancelled, Assert.Single(messages).Text);
        s.Editor.AnswerSecondWire("A");
        Assert.Empty(s.Store.Current.Wires);
    }

    [Fact]
    public void AnUndo_OnAHiddenSheetWithADrawingTool_BuildsNoScene()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.IsShown = false;
        var rebuilds = 0;
        s.Editor.PropertyChanged += (_, e) => rebuilds += e.PropertyName == nameof(SheetEditorViewModel.Scene) ? 1 : 0;

        s.Store.Undo();
        s.Store.Redo();

        Assert.Equal(0, rebuilds);
        Assert.Null(s.Editor.RoutingStartPin); // the wire being drawn was still aborted
    }

    [Fact]
    public void AnUndo_KeepsTheSelection_WithTheSelectTool()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseSelect();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));
        var selected = s.Editor.State.Selected.ToHashSet(); // a copy: State.Selected is one set, mutated in place
        Assert.NotEmpty(selected);

        s.Store.Undo(); // removes Lamp2's symbol, not the selected one

        Assert.Equal(selected, s.Editor.State.Selected);
    }

    [Fact]
    public void Label_ClickOnTheDrawnWire_AttachesIt_ThenReturnsToSelect()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        var a = PinPosition(s.Editor, s.Lamp1, "1");
        var b = PinPosition(s.Editor, s.Lamp2, "1");
        s.Editor.PointerDown(a);
        s.Editor.PointerDown(b);
        var wire = Assert.Single(s.Store.Current.Wires.Values);
        var points = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var midLeg = new Point2((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2);

        s.Editor.UseLabel("HEADLAMP");
        s.Editor.PointerDown(midLeg);

        var label = Assert.Single(s.Store.Current.Sheets[Sheet1].Labels.Values);
        Assert.Equal("HEADLAMP", label.SignalName);
        Assert.Equal(wire.Id, label.AttachedWireId);
        Assert.Equal("SELECT", s.Editor.ActiveToolName);
    }

    [Fact]
    public void Text_IsPlacedWhereClicked()
    {
        var s = NewSetup();

        s.Editor.UseText("Relay K1 sits in A1.");
        s.Editor.PointerDown(new Point2(20, 20));

        var note = Assert.Single(s.Store.Current.Sheets[Sheet1].Texts.Values);
        Assert.Equal("Relay K1 sits in A1.", note.Text);
        Assert.Equal(new Point2(20, 20), note.Position);
    }

    [Fact]
    public void WithGridSnapOn_APlacedSymbolLandsOnTheGrid()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: false, ortho: false);

        Place(s.Editor, s.Lamp1, new Point2(51.1, 99.2));

        Assert.Equal(new Point2(50, 100), Assert.Single(s.Store.Current.Sheets[Sheet1].Symbols.Values).Position);
    }

    [Fact]
    public void RotateAndMirror_ActOnTheSelectedSymbols()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var symbolId = s.Store.Current.Sheets[Sheet1].Symbols.Keys.Single();
        s.Editor.State.ReplaceSelection([EntityRef.Of(symbolId)]);

        Assert.True(s.Editor.RotateSelection());
        Assert.True(s.Editor.MirrorSelection());

        var symbol = s.Store.Current.Sheets[Sheet1].Symbols[symbolId];
        Assert.Equal(Rotation.R270, symbol.Rotation); // turned 90°, then mirrored across the vertical: the turn flips
        Assert.True(symbol.Mirrored);
    }

    [Fact]
    public void OneSymbol_TurnsInPlace_AboutTheCentreOfItsDrawing_WithItsPinsOnTheGrid()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var symbolId = s.Store.Current.Sheets[Sheet1].Symbols.Keys.Single();
        Rect2 Body() => s.Editor.Scene.Items.OfType<SymbolRefRenderItem>().Single(i => i.Owner == EntityRef.Of(symbolId)).Bounds;
        var before = Body();
        s.Editor.State.ReplaceSelection([EntityRef.Of(symbolId)]);

        for (var turn = 0; turn < 4; turn++)
        {
            Assert.True(s.Editor.RotateSelection());
            var after = Body();
            Assert.True(Math.Abs(after.Centre.X - before.Centre.X) <= 1.25 + 1e-9);
            Assert.True(Math.Abs(after.Centre.Y - before.Centre.Y) <= 1.25 + 1e-9);
            foreach (var pin in s.Editor.Scene.Items.OfType<PinMarkerRenderItem>())
            {
                Assert.Equal(0, Math.Round(pin.Position.X / 2.5, 9) % 1);
                Assert.Equal(0, Math.Round(pin.Position.Y / 2.5, 9) % 1);
            }
        }

        Assert.Equal(before, Body()); // four quarter turns: back where it was
        var placed = s.Store.Current.Sheets[Sheet1].Symbols[symbolId];
        Assert.True(s.Editor.MirrorSelection());
        Assert.True(s.Editor.MirrorSelection());
        Assert.Equal(placed, s.Store.Current.Sheets[Sheet1].Symbols[symbolId]); // two mirrors too
    }

    [Fact]
    public void TheTextUnderThePointer_ShowsItsBox_BeforeAnyPress()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        var tag = s.Editor.Scene.Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);

        s.Editor.PointerMove(tag.Bounds.Centre);
        Assert.Equal(tag.Bounds, s.Editor.State.HoverText);

        s.Editor.PointerMove(new Point2(200, 200));
        Assert.Null(s.Editor.State.HoverText);

        s.Editor.PointerMove(tag.Bounds.Centre);
        Assert.True(s.Store.Execute(new SetSymbolText(Sheet1, s.Store.Current.Sheets[Sheet1].Symbols.Keys.Single(), TextField.Tag, new SymbolText { At = new Point2(40, 40) })).Succeeded);
        _ = s.Editor.Scene;
        Assert.Null(s.Editor.State.HoverText); // the text moved under a still pointer: no box left behind
    }

    [Fact]
    public void RotateWithNothingSelected_DoesNothing()
    {
        var s = NewSetup();

        Assert.False(s.Editor.RotateSelection());
        Assert.False(s.Store.CanUndo);
    }

    [Fact]
    public void DeleteSelection_TheOnlySymbol_DeletesTheDeviceAndItsWires_EitherWay()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var lamp1Symbol = s.Store.Current.Sheets[Sheet1].Symbols.Values.Single(x => x.DeviceId == s.Lamp1).Id;

        s.Editor.State.ReplaceSelection([EntityRef.Of(lamp1Symbol)]);
        Assert.True(s.Editor.DeleteSelection(withDevices: false));
        Assert.False(s.Store.Current.Devices.ContainsKey(s.Lamp1)); // CR-06: its only symbol went, so the device goes too
        Assert.Empty(s.Store.Current.Wires);

        s.Store.Undo();
        Assert.Single(s.Store.Current.Wires);
        s.Editor.State.ReplaceSelection([EntityRef.Of(lamp1Symbol)]);
        Assert.True(s.Editor.DeleteSelection(withDevices: true));
        Assert.False(s.Store.Current.Devices.ContainsKey(s.Lamp1));
        Assert.Empty(s.Store.Current.Wires);
        Assert.Empty(s.Editor.State.Selected);
    }

    [Fact]
    public void Escape_InAnotherTool_ReturnsToSelect()
    {
        var s = NewSetup();
        s.Editor.UseWire();

        s.Editor.Cancel();

        Assert.Equal("SELECT", s.Editor.ActiveToolName);
        Assert.IsType<SelectTool>(s.Editor.ActiveTool);
    }

    [Fact]
    public void ARejectedCommand_IsReported_AndTheToolStaysActive()
    {
        var s = NewSetup();
        var messages = new List<string>();
        s.Editor.Message += (_, m) => messages.Add(m.Text);
        s.Store.Execute(new DeleteDevice(s.Lamp1)); // placing its symbol will now be rejected

        s.Editor.UsePlaceDevice(s.Lamp1);
        s.Editor.PointerDown(new Point2(10, 10));

        Assert.Single(messages);
        Assert.Equal("PLACEDEVICE", s.Editor.ActiveToolName);
    }

    [Fact]
    public void DeletingTheSheet_RaisesSheetRemoved_Once()
    {
        var s = NewSetup();
        var raised = 0;
        s.Editor.SheetRemoved += (_, _) => raised++;

        s.Store.Execute(new DeleteSheet(Sheet1));
        s.Store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }));

        Assert.Equal(1, raised);
        Assert.True(s.Editor.IsRemoved);
    }

    [Fact]
    public void Splice_ClickOnAWire_SplitsItThroughANewSplice_AsOneUndoStep()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var original = Assert.Single(s.Store.Current.Wires.Values);
        var points = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var onWire = new Point2((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2);
        var before = s.Store.Current;
        s.Editor.UseSelect();

        s.Editor.UseSplice();
        s.Editor.PointerDown(onWire);

        var document = s.Store.Current;
        var splice = Assert.Single(document.Devices.Values, d => ConnectionDevices.Is(d, Dcad.Core.Library.FunctionTypes.Splice));
        Assert.Equal("SP1", splice.Tag);
        Assert.Equal(2, document.Wires.Count);
        Assert.Contains(document.Wires.Values, w => w.A == original.A && w.B == new PinRef(splice.Id, "P", "1") && w.Number == original.Number);
        Assert.Contains(document.Wires.Values, w => w.A == new PinRef(splice.Id, "P", "2") && w.B == original.B);
        Assert.Equal(2, document.Sheets[Sheet1].WireGraphics.Count);
        Assert.Equal("SELECT", s.Editor.ActiveToolName);

        s.Store.Undo();
        Assert.Equal(before, s.Store.Current);
    }

    [Fact]
    public void Splice_BothDrawingsKeepTheRoutingKindAndTheExtensionData()
    {
        const string Key = "com.example.note";
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(new Point2(100, 120));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var graphic = Assert.Single(s.Store.Current.Sheets[Sheet1].WireGraphics.Values);
        s.Store.Execute(new Dcad.Core.Commands.Extensions.SetExtensionData(EntityRef.Of(graphic.Id), Key, "1"));
        Assert.Equal("1", s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id].Ext[Key]);
        var points = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var onLastLeg = new Point2((points[^2].X + points[^1].X) / 2, (points[^2].Y + points[^1].Y) / 2);
        s.Editor.UseSelect();

        s.Editor.UseSplice();
        s.Editor.PointerDown(onLastLeg);

        var halves = s.Store.Current.Sheets[Sheet1].WireGraphics.Values.ToList();
        Assert.Equal(2, halves.Count);
        Assert.All(halves, half =>
        {
            Assert.Equal(WireRouting.Manual, half.Routing);
            Assert.Equal("1", half.Ext[Key]);
        });
    }

    [Theory]
    [InlineData(0, -60)]
    [InlineData(0, 60)]
    [InlineData(-100, 0)]
    public void Splice_LinesItsPinsUpWithTheSplitSegment_SoNoHalfRunsDiagonally(double dx, double dy)
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(200, 100));
        Place(s.Editor, s.Lamp2, new Point2(200 + dx, 100 + dy));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var points = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var longest = Enumerable.Range(0, points.Count - 1).MaxBy(i => Math.Abs(points[i + 1].X - points[i].X) + Math.Abs(points[i + 1].Y - points[i].Y));
        var onWire = new Point2((points[longest].X + points[longest + 1].X) / 2, (points[longest].Y + points[longest + 1].Y) / 2);
        s.Editor.UseSelect();

        s.Editor.UseSplice();
        s.Editor.PointerDown(onWire);

        Assert.Equal(2, s.Store.Current.Wires.Count);
        Assert.All(s.Editor.Scene.Items.OfType<WireRenderItem>(), wire =>
        {
            for (var i = 0; i < wire.Points.Count - 1; i++)
            {
                Assert.True(wire.Points[i].X == wire.Points[i + 1].X || wire.Points[i].Y == wire.Points[i + 1].Y, $"segment {i} of {string.Join(' ', wire.Points)}");
            }
        });
    }

    [Fact]
    public void OffSheet_EndsTheWireAtThePointer_ConnectedToThePinOnTheOtherSheet()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerMove(new Point2(380, 100));

        Assert.True(s.Editor.FinishWireOffSheet(new PinRef(s.Lamp2, "X1", "1")));

        var wire = Assert.Single(s.Store.Current.Wires.Values);
        Assert.Equal(new PinRef(s.Lamp2, "X1", "1"), wire.B);
        var end = Assert.IsType<OffSheetAnchor>(Assert.Single(s.Store.Current.Sheets[Sheet1].WireGraphics.Values).End);
        Assert.Equal(new Point2(380, 100), end.Position);
        Assert.Equal(Direction.Right, end.Direction);
    }

    [Fact]
    public void RotateSelection_OffSheetArrow_RotatesThroughAllFourDirections()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerMove(new Point2(380, 100));
        Assert.True(s.Editor.FinishWireOffSheet(new PinRef(s.Lamp2, "X1", "1")));

        var graphic = Assert.Single(s.Store.Current.Sheets[Sheet1].WireGraphics.Values);
        Assert.Equal(Direction.Right, Assert.IsType<OffSheetAnchor>(graphic.End).Direction);

        // Select the wire graphic directly (as when clicking the arrow marker)
        s.Editor.State.ReplaceSelection([EntityRef.Of(graphic.Id)]);

        // 1. Right -> Up
        Assert.True(s.Editor.RotateSelection());
        var g1 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Up, Assert.IsType<OffSheetAnchor>(g1.End).Direction);

        // 2. Up -> Left
        Assert.True(s.Editor.RotateSelection());
        var g2 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Left, Assert.IsType<OffSheetAnchor>(g2.End).Direction);

        // 3. Left -> Down
        Assert.True(s.Editor.RotateSelection());
        var g3 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Down, Assert.IsType<OffSheetAnchor>(g3.End).Direction);

        // 4. Down -> Right
        Assert.True(s.Editor.RotateSelection());
        var g4 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Right, Assert.IsType<OffSheetAnchor>(g4.End).Direction);
    }

    [Fact]
    public void MirrorSelection_OffSheetArrow_FlipsLeftAndRight()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerMove(new Point2(380, 100));
        Assert.True(s.Editor.FinishWireOffSheet(new PinRef(s.Lamp2, "X1", "1")));

        var graphic = Assert.Single(s.Store.Current.Sheets[Sheet1].WireGraphics.Values);
        Assert.Equal(Direction.Right, Assert.IsType<OffSheetAnchor>(graphic.End).Direction);

        s.Editor.State.ReplaceSelection([EntityRef.Of(graphic.Id)]);

        // Right -> Left
        Assert.True(s.Editor.MirrorSelection());
        var g1 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Left, Assert.IsType<OffSheetAnchor>(g1.End).Direction);

        // Left -> Right
        Assert.True(s.Editor.MirrorSelection());
        var g2 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Right, Assert.IsType<OffSheetAnchor>(g2.End).Direction);
    }

    [Fact]
    public void RotateSelection_WhenWireSelected_RotatesOffSheetArrow()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerMove(new Point2(380, 100));
        Assert.True(s.Editor.FinishWireOffSheet(new PinRef(s.Lamp2, "X1", "1")));

        var graphic = Assert.Single(s.Store.Current.Sheets[Sheet1].WireGraphics.Values);
        // Select the wire (as when clicking the wire line)
        s.Editor.State.ReplaceSelection([EntityRef.Of(graphic.WireId)]);

        Assert.True(s.Editor.RotateSelection());
        var g1 = s.Store.Current.Sheets[Sheet1].WireGraphics[graphic.Id];
        Assert.Equal(Direction.Up, Assert.IsType<OffSheetAnchor>(g1.End).Direction);
    }

    [Fact]
    public void OffSheet_WithNoWireInProgress_IsReported()
    {
        var s = NewSetup();
        var messages = new List<string>();
        s.Editor.Message += (_, m) => messages.Add(m.Text);

        Assert.False(s.Editor.FinishWireOffSheet(new PinRef(s.Lamp2, "X1", "1")));

        Assert.Single(messages);
        Assert.Empty(s.Store.Current.Wires);
    }

    /// <summary>Wire E1.X1.1-E2.X1.1 drawn, then a second wire started on E1.X1.1 towards E2.X1.2 (question pending).</summary>
    private static (Setup Setup, List<string> Questions) WithASecondWireOnAPin()
    {
        var s = NewSetup();
        var questions = new List<string>();
        s.Editor.SecondWireQuestion += (_, q) => questions.Add(q);
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "2"));
        return (s, questions);
    }

    [Fact]
    public void SecondWireOnAPin_AsksFirst_AndAllowAddsIt()
    {
        var (s, questions) = WithASecondWireOnAPin();

        Assert.Contains("E1.X1.1", Assert.Single(questions));
        Assert.Single(s.Store.Current.Wires);

        s.Editor.AnswerSecondWire(string.Empty); // default: allow
        Assert.Equal(2, s.Store.Current.Wires.Count);
    }

    [Fact]
    public void SecondWireOnAPin_CancelDropsIt()
    {
        var (s, _) = WithASecondWireOnAPin();

        s.Editor.AnswerSecondWire("C");

        Assert.Single(s.Store.Current.Wires);
    }

    [Fact]
    public void SecondWireOnAPin_SpliceRoutesBothThroughANewSplice_AsOneUndoStep()
    {
        var (s, _) = WithASecondWireOnAPin();
        var before = s.Store.Current;
        var pin = new PinRef(s.Lamp1, "X1", "1");

        s.Editor.AnswerSecondWire("S");

        var document = s.Store.Current;
        var splice = Assert.Single(document.Devices.Values, d => ConnectionDevices.Is(d, Dcad.Core.Library.FunctionTypes.Splice));
        Assert.Equal(3, splice.Functions["1"].Points.Count);
        Assert.Equal(3, document.Wires.Count);
        Assert.Single(document.Wires.Values, w => w.A == pin || w.B == pin);
        Assert.Contains(document.Wires.Values, w => w.A == new PinRef(splice.Id, "P", "3") && w.B == new PinRef(s.Lamp2, "X1", "2"));
        Assert.Equal(3, document.Wires.Values.Select(w => w.Number).Distinct().Count());

        s.Store.Undo();
        Assert.Equal(before, s.Store.Current);
    }

    [Fact]
    public void SecondWireOnAPin_WithoutAnyoneToAsk_IsAllowed()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "2"));

        Assert.Equal(2, s.Store.Current.Wires.Count);
    }

    [Fact]
    public void ObjectSnapOn_PointerMove_ShowsThePinSnapMarker()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var pin = PinPosition(s.Editor, s.Lamp1, "1");

        s.Editor.PointerMove(new Point2(pin.X + 1, pin.Y));

        Assert.Equal(SnapKind.Pin, s.Editor.State.Snap?.Kind);
    }

    [Fact]
    public void ANewPage_FitsThePage_WhenTheCanvasIsSized_ButOnlyOnce()
    {
        var s = NewSetup();
        s.Editor.State.Viewport = s.Editor.State.Viewport with { ScreenWidth = 1000, ScreenHeight = 700 };

        s.Editor.CanvasSized();

        var fitted = s.Editor.State.Viewport;
        Assert.Equal(new Point2(420.0 / 2, 297.0 / 2), fitted.Center);
        Assert.True(fitted.Zoom * 420 <= 1000 && fitted.Zoom * 420 > 900);

        s.Editor.State.Viewport = fitted with { Zoom = 9 };
        s.Editor.CanvasSized();

        Assert.Equal(9, s.Editor.State.Viewport.Zoom);
    }

    [Fact]
    public void ARememberedView_IsNotReplacedByTheFirstFit()
    {
        var s = NewSetup();

        s.Editor.ViewState = "10 20 3";
        s.Editor.CanvasSized();

        Assert.Equal(new Point2(10, 20), s.Editor.State.Viewport.Center);
        Assert.Equal(3, s.Editor.State.Viewport.Zoom);
    }

    [Theory]
    [InlineData("")]
    [InlineData("10 20")]
    [InlineData("a b c")]
    [InlineData("10 20 0")]
    [InlineData("10 20 -1")]
    [InlineData("NaN 20 1")]
    [InlineData("10 20 Infinity")]
    public void ADamagedView_IsIgnored(string state)
    {
        var s = NewSetup();
        var before = s.Editor.State.Viewport;

        s.Editor.ViewState = state;

        Assert.Equal(before, s.Editor.State.Viewport);
    }

    [Fact]
    public void AViewState_RoundTrips_AndTooMuchZoomIsLimited()
    {
        var s = NewSetup();
        s.Editor.ViewState = "1.5 -2.25 3.125";
        var saved = s.Editor.ViewState;

        var other = NewSetup();
        other.Editor.ViewState = saved;

        Assert.Equal(s.Editor.State.Viewport, other.Editor.State.Viewport);

        other.Editor.ViewState = "0 0 100000";
        Assert.Equal(Viewport.MaxZoom, other.Editor.State.Viewport.Zoom);
    }

    [Fact]
    public void ZoomPage_Fits_AndAskedAgain_GoesBack_UnlessTheViewMoved()
    {
        var s = NewSetup();
        s.Editor.ViewState = "10 20 3";
        var start = s.Editor.State.Viewport;

        s.Editor.ZoomToPage();
        Assert.NotEqual(start, s.Editor.State.Viewport);

        s.Editor.ZoomToPage();
        Assert.Equal(start, s.Editor.State.Viewport);

        s.Editor.ZoomToPage();
        s.Editor.State.Viewport = s.Editor.State.Viewport with { Zoom = 5 };
        var moved = s.Editor.State.Viewport;
        s.Editor.ZoomToPage();
        Assert.NotEqual(moved, s.Editor.State.Viewport); // fits again rather than going back
        Assert.NotEqual(start, s.Editor.State.Viewport);
    }

    [Fact]
    public void ZoomContent_FitsWhatIsDrawn_AnEmptyPageFitsThePage()
    {
        var s = NewSetup();
        s.Editor.ZoomToContent();
        var page = s.Editor.State.Viewport;
        Assert.Equal(new Point2(210, 148.5), page.Center);

        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.ZoomToContent();

        Assert.True(s.Editor.State.Viewport.Zoom > page.Zoom);
        Assert.InRange(s.Editor.State.Viewport.Center.X, 30, 70);
    }

    [Fact]
    public void Zoom100_IsRealSize_AndASteppedZoomKeepsTheCentre()
    {
        var s = NewSetup();
        s.Editor.ViewState = "10 20 3";

        s.Editor.ZoomToFullSize();
        Assert.Equal(Viewport.FullSizeZoom, s.Editor.State.Viewport.Zoom);

        s.Editor.ZoomStep(closer: true);
        Assert.Equal(Viewport.FullSizeZoom * 1.2, s.Editor.State.Viewport.Zoom, 9);
        Assert.Equal(new Point2(10, 20), s.Editor.State.Viewport.Center);

        s.Editor.ZoomStep(closer: false);
        Assert.Equal(Viewport.FullSizeZoom, s.Editor.State.Viewport.Zoom, 9);
    }

    [Fact]
    public void ZoomWindow_Zooms_AndGivesTheRunningToolBack_WithItsGesture()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        var target = PinPosition(s.Editor, s.Lamp2, "1");

        s.Editor.UseZoomWindow();
        Assert.Equal("ZOOM W", s.Editor.ActiveToolName);
        s.Editor.PointerDown(new Point2(100, 90));
        s.Editor.PointerUp(new Point2(200, 110));

        Assert.Equal("WIRE", s.Editor.ActiveToolName);
        Assert.Equal(new Point2(150, 100), s.Editor.State.Viewport.Center);
        s.Editor.PointerDown(target);
        Assert.Single(s.Store.Current.Wires); // the wire started before the zoom ends here
    }

    [Fact]
    public void EscDuringZoomWindow_GivesTheToolBack()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        var view = s.Editor.State.Viewport;

        s.Editor.UseZoomWindow();
        s.Editor.PointerDown(new Point2(1, 1));
        s.Editor.Cancel();

        Assert.Equal("WIRE", s.Editor.ActiveToolName);
        Assert.Equal(view, s.Editor.State.Viewport);
        Assert.Null(s.Editor.State.ToolPreview);
    }

    [Fact]
    public void UndoDuringZoomWindow_AbortsTheWaitingToolsGesture()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.UseZoomWindow();

        s.Store.Undo();

        Assert.Equal("WIRE", s.Editor.ActiveToolName);
        Assert.Null(s.Editor.RoutingStartPin);
    }

    [Fact]
    public void AnotherToolDuringZoomWindow_EndsTheWaitForAPendingWire()
    {
        var s = NewSetup();
        var pending = PendingWire(s);
        s.Editor.ContinuePendingWire(pending);
        bool? ended = null;
        s.Editor.PendingWireEnded += (_, completed) => ended = completed;
        s.Editor.UseZoomWindow();

        s.Editor.UseSelect();

        Assert.False(ended);
        Assert.IsType<SelectTool>(s.Editor.ActiveTool);
    }

    [Fact]
    public void APendingWireEndedElsewhere_StopsEmphasizingFreePins()
    {
        var s = NewSetup();
        s.Editor.ContinuePendingWire(PendingWire(s));
        Assert.True(s.Editor.State.EmphasizeFreePins);

        s.Editor.DropPendingWire();

        Assert.False(s.Editor.State.EmphasizeFreePins);
    }

    [Fact]
    public void ADroppedPendingWire_LeavesASelectToolThatKeepsOrtho()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: false, snapToObjects: true, ortho: true);
        s.Editor.ContinuePendingWire(PendingWire(s));

        s.Editor.DropPendingWire();

        Assert.True(Assert.IsType<SelectTool>(s.Editor.ActiveTool).Ortho);
    }

    [Fact]
    public void ADrag_EndsWithItsPress_WhenTheCaptureIsLost()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        s.Editor.PointerDown(new Point2(57.5, 100));
        s.Editor.PointerMove(new Point2(80, 120));
        Assert.NotNull(s.Editor.State.Moving);
        var before = s.Store.Current;

        s.Editor.PointerCaptureLost();
        s.Editor.PointerMove(new Point2(90, 130));
        s.Editor.PointerUp(new Point2(90, 130));

        Assert.Null(s.Editor.State.Moving);
        Assert.Equal(before, s.Store.Current);
    }

    [Fact]
    public void TheHoverRing_DoesNotOutliveItsPin()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        var pin = PinPosition(s.Editor, s.Lamp1, "1");
        s.Editor.PointerMove(pin);
        Assert.Equal(pin, s.Editor.State.HoverPin);

        s.Editor.PointerDown(pin);
        s.Editor.PointerUp(pin);
        Assert.True(s.Editor.DeleteSelection(withDevices: false));

        Assert.Null(s.Editor.State.HoverPin);
    }

    [Fact]
    public void APendingWireEndedElsewhere_IsNotGivenBackAfterZoomWindow()
    {
        var s = NewSetup();
        s.Editor.ContinuePendingWire(PendingWire(s));
        s.Editor.UseZoomWindow();

        s.Editor.DropPendingWire();
        s.Editor.Cancel();

        Assert.False(s.Editor.IsContinuingPendingWire);
        Assert.Equal("SELECT", s.Editor.ActiveToolName);
    }

    [Fact]
    public void OrthoChangedDuringZoomWindow_ReachesTheWaitingTool()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        s.Editor.UseZoomWindow();

        s.Editor.ApplyModes(snapToGrid: false, snapToObjects: true, ortho: true);
        s.Editor.Cancel();

        Assert.True(Assert.IsType<WireTool>(s.Editor.ActiveTool).Ortho);
    }

    [Fact]
    public void APageNotYetShown_HasNoViewToRemember()
    {
        var s = NewSetup();
        Assert.Null(s.Editor.ViewState);

        s.Editor.CanvasSized();

        Assert.NotNull(s.Editor.ViewState);
    }

    private static PendingOffSheetWire PendingWire(Setup s)
    {
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        return s.Editor.BreakWireOffSheet()!;
    }

    [Fact]
    public void AltHeld_MeansNoSnap()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var pin = PinPosition(s.Editor, s.Lamp1, "1");

        s.Editor.PointerMove(pin);
        Assert.Equal(SnapKind.Pin, s.Editor.State.Snap?.Kind);

        s.Editor.PointerMove(pin, Dcad.Canvas.Tools.ToolModifiers.Alt);
        Assert.Null(s.Editor.State.Snap);
        Assert.Null(s.Editor.SnapText);
    }

    [Fact]
    public void TheSnapText_NamesThePin()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));

        s.Editor.PointerMove(PinPosition(s.Editor, s.Lamp1, "1"));

        Assert.Contains("E1.X1.1", s.Editor.SnapText, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGridStep_SnapsThePointer_AndIsKeptWithTheView()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: false, ortho: false);

        s.Editor.GridStepMm = 10;
        s.Editor.PointerMove(new Point2(14, 26));
        Assert.Equal(new Point2(10, 30), s.Editor.State.Snap?.WorldPoint);

        s.Editor.ViewState = "1 2 3"; // a view of its own: a page still waiting for its first fit remembers nothing
        var other = NewSetup();
        other.Editor.ViewState = s.Editor.ViewState;
        Assert.Equal(10, other.Editor.GridStepMm);

        other.Editor.ViewState = "1 2 3"; // saved before pages had a grid step: keeps the step it has
        Assert.Equal(10, other.Editor.GridStepMm);
    }

    [Theory]
    [InlineData("1e-9")] // would ask the renderer for more dots than an int can count
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1000")]
    [InlineData("NaN")]
    public void ADamagedGridStep_IsIgnored(string step)
    {
        var s = NewSetup();
        s.Editor.GridStepMm = 10;

        s.Editor.ViewState = $"1 2 3 {step}";

        Assert.Equal(10, s.Editor.GridStepMm);
        Assert.Equal(3, s.Editor.State.Viewport.Zoom); // the rest of the view is still good
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void AGridStepThatCannotSnap_IsRefused(double step)
    {
        var s = NewSetup();

        s.Editor.GridStepMm = step;

        Assert.Equal(2.5, s.Editor.GridStepMm);
    }

    [Fact]
    public void HidingTheGrid_LeavesItsSnapping()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: false, ortho: false);

        s.Editor.ShowGrid = false;
        s.Editor.PointerMove(new Point2(3, 3));

        Assert.Null(s.Editor.ShownGridStepMm);
        Assert.Equal(SnapKind.Grid, s.Editor.State.Snap?.Kind);

        s.Editor.ShowGrid = true;
        Assert.Equal(2.5, s.Editor.ShownGridStepMm);
    }

    [Fact]
    public void TheCursor_FollowsTheTool()
    {
        var s = NewSetup();
        Assert.Equal(PageCursor.Select, s.Editor.CursorKind);

        s.Editor.UseWire();
        Assert.Equal(PageCursor.Wire, s.Editor.CursorKind);

        s.Editor.UseMove();
        Assert.Equal(PageCursor.Move, s.Editor.CursorKind);

        s.Editor.UsePlaceDevice(s.Lamp1);
        Assert.Equal(PageCursor.Place, s.Editor.CursorKind);
    }

    [Fact]
    public void TheHover_FollowsThePointer_AndNeverChangesTheSelection()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        Assert.Empty(s.Editor.State.Selected);

        s.Editor.PointerMove(new Point2(50, 100));
        Assert.Equal(EntityKind.Symbol, s.Editor.State.Hover?.Kind);
        Assert.Empty(s.Editor.State.Selected);

        s.Editor.PointerMove(new Point2(300, 250));
        Assert.Null(s.Editor.State.Hover);
    }

    [Fact]
    public void TheStatus_IsTheSnappedPosition_AndWhileDrawingTheLengthOfTheLeg()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: true, ortho: false);
        s.Editor.PointerMove(new Point2(300.4, 200.4));
        Assert.Equal("X 300.0 Y 200.0 mm", s.Editor.CursorStatus(new Point2(300.4, 200.4)));

        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var pin = PinPosition(s.Editor, s.Lamp1, "1");
        s.Editor.UseWire();
        s.Editor.PointerDown(pin);
        s.Editor.PointerMove(new Point2(pin.X, pin.Y + 40));

        Assert.Contains(" L ", s.Editor.CursorStatus(new Point2(pin.X, pin.Y + 40)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheStatus_ShowsHowFarAMoveHasGone()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));

        s.Editor.UseMove();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerMove(new Point2(70, 100));

        Assert.Contains("ΔX 20.0 ΔY 0.0", s.Editor.CursorStatus(new Point2(70, 100)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheTooltip_NamesThePin_TheSymbol_AndNothingOnEmptyPaper()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        s.Editor.UseSelect();

        var pin = PinPosition(s.Editor, s.Lamp1, "1");
        s.Editor.PointerMove(pin);
        var pinTip = s.Editor.TooltipAt(pin);
        Assert.StartsWith("E1.X1.1 — ", pinTip, StringComparison.Ordinal);
        Assert.EndsWith("1", pinTip, StringComparison.Ordinal); // wire 1

        s.Editor.PointerMove(new Point2(60, 105));
        Assert.StartsWith("E1 · ", s.Editor.TooltipAt(new Point2(60, 105)), StringComparison.Ordinal);

        s.Editor.PointerMove(new Point2(300, 250));
        Assert.Null(s.Editor.TooltipAt(new Point2(300, 250)));
    }

    [Fact]
    public void TheTooltipOfAWire_SaysWhereItRuns()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        var a = PinPosition(s.Editor, s.Lamp1, "1");
        s.Editor.PointerDown(a);
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var points = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var longest = Enumerable.Range(0, points.Count - 1).MaxBy(i => Math.Abs(points[i + 1].X - points[i].X) + Math.Abs(points[i + 1].Y - points[i].Y));
        var mid = new Point2((points[longest].X + points[longest + 1].X) / 2, (points[longest].Y + points[longest + 1].Y) / 2);
        s.Editor.UseSelect();

        s.Editor.PointerMove(mid);
        var tip = s.Editor.TooltipAt(mid);

        Assert.Contains("E1.X1.1 → E2.X1.1", tip, StringComparison.Ordinal);
        Assert.Contains("mm²", tip, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEmptyPaperInsideARoutedWiresBounds_IsNotTheWire()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(200, 200));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var points = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        Assert.True(points.Count > 2); // routed with a corner: its bounds are a big rectangle
        var inside = new Point2((points[0].X + points[^1].X) / 2, (points[0].Y + points[^1].Y) / 2);
        s.Editor.UseSelect();

        s.Editor.PointerMove(inside);
        Assert.Null(s.Editor.State.Hover);
        Assert.Null(s.Editor.TooltipAt(inside));

        var longest = Enumerable.Range(0, points.Count - 1).MaxBy(i => Math.Abs(points[i + 1].X - points[i].X) + Math.Abs(points[i + 1].Y - points[i].Y));
        var onTheWire = new Point2((points[longest].X + points[longest + 1].X) / 2, (points[longest].Y + points[longest + 1].Y) / 2);
        s.Editor.PointerMove(onTheWire);
        Assert.Equal(EntityKind.Wire, s.Editor.State.Hover?.Kind);
    }

    [Fact]
    public void TheMoveStatus_IsTheMoveARelease_WouldMake()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: false, ortho: true);

        s.Editor.UseMove();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerMove(new Point2(70.4, 103.1)); // on the grid 70, 102.5, and ORTHO keeps only the longer axis

        Assert.Contains("ΔX 20.0 ΔY 0.0", s.Editor.CursorStatus(new Point2(70.4, 103.1)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMoveStatus_NeverReadsMinusZero()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));
        s.Editor.ApplyModes(snapToGrid: false, snapToObjects: false, ortho: false);

        s.Editor.UseMove();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerMove(new Point2(49.98, 99.97));

        Assert.Contains("ΔX 0.0 ΔY 0.0", s.Editor.CursorStatus(new Point2(49.98, 99.97)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMoveStatus_EndsWithTheMove()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));

        s.Editor.UseMove();
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerMove(new Point2(70, 100));
        s.Editor.PointerUp(new Point2(70, 100));

        Assert.DoesNotContain("Δ", s.Editor.CursorStatus(new Point2(70, 100)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheWireStatus_IsTheWholeSegment_NotItsLastLeg()
    {
        var s = NewSetup();
        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: true, ortho: false);
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        var pin = PinPosition(s.Editor, s.Lamp1, "1");
        s.Editor.UseWire();
        s.Editor.PointerDown(pin);

        // 100 mm along and 2.5 mm down: a corner, and two legs.
        var cursor = new Point2(pin.X + 100, pin.Y + 2.5);
        s.Editor.PointerMove(cursor);

        Assert.Contains("L 102.5 mm", s.Editor.CursorStatus(cursor), StringComparison.Ordinal);
    }

    [Fact]
    public void ThePinTooltip_DoesNotNeedTheSnap()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        var pin = PinPosition(s.Editor, s.Lamp1, "1");

        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: false, ortho: false);
        s.Editor.PointerMove(pin);
        Assert.StartsWith("E1.X1.1 — ", s.Editor.TooltipAt(pin), StringComparison.Ordinal);
        Assert.Equal(new LocalPinRef("X1", "1"), s.Editor.PinAt(pin)?.Pin);

        s.Editor.ApplyModes(snapToGrid: true, snapToObjects: true, ortho: false);
        s.Editor.PointerMove(pin, Dcad.Canvas.Tools.ToolModifiers.Alt); // Alt
        Assert.StartsWith("E1.X1.1 — ", s.Editor.TooltipAt(pin), StringComparison.Ordinal);
    }

    [Fact]
    public void ThePinTooltip_SaysTheDirectionInTheUiLanguage()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        var pin = PinPosition(s.Editor, s.Lamp1, "1");

        s.Editor.PointerMove(pin);

        Assert.Contains($"({SchematicStrings.TooltipPinPassive})", s.Editor.TooltipAt(pin), StringComparison.Ordinal);
    }

    [Fact]
    public void LeavingThePage_LeavesNoHoverOrSnapBehind()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        s.Editor.UseSelect();
        s.Editor.PointerMove(new Point2(50, 100));
        Assert.NotNull(s.Editor.State.Hover);

        s.Editor.PointerExited();

        Assert.Null(s.Editor.State.Hover);
        Assert.Null(s.Editor.State.Snap);
    }
}
