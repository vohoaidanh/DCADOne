// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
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
            new AddDevice(new Device { Id = lamp1, Tag = "E1", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = lamp2, Tag = "E2", PartId = TestParts.Lamp.Id }),
            new AddSheet(new Sheet { Id = Sheet1, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }),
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
        var symbols = editor.Sheet!.Symbols.Values.Where(s => s.DeviceId == device).Select(s => RenderOwner.Of(s.Id)).ToHashSet();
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
        Assert.True(s.Store.Execute(new AddDevice(new Device { Id = added, Tag = "E3", PartId = TestParts.Lamp.Id })).Succeeded);
        var messages = new List<EditorMessage>();
        s.Editor.Message += (_, message) => messages.Add(message);
        s.Editor.UsePlaceDevice(added);

        s.Store.Undo(); // the device being placed is gone

        Assert.Equal("SELECT", s.Editor.ActiveToolName);
        s.Editor.PointerDown(new Point2(50, 100));
        s.Editor.PointerUp(new Point2(50, 100));
        Assert.Empty(messages);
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
        s.Editor.State.ReplaceSelection([RenderOwner.Of(symbolId)]);

        Assert.True(s.Editor.RotateSelection());
        Assert.True(s.Editor.MirrorSelection());

        var symbol = s.Store.Current.Sheets[Sheet1].Symbols[symbolId];
        Assert.Equal(Rotation.R90, symbol.Rotation);
        Assert.True(symbol.Mirrored);
    }

    [Fact]
    public void RotateWithNothingSelected_DoesNothing()
    {
        var s = NewSetup();

        Assert.False(s.Editor.RotateSelection());
        Assert.False(s.Store.CanUndo);
    }

    [Fact]
    public void DeleteSelection_SymbolOnly_KeepsTheDevice_WithDevice_RemovesItAndItsWires()
    {
        var s = NewSetup();
        Place(s.Editor, s.Lamp1, new Point2(50, 100));
        Place(s.Editor, s.Lamp2, new Point2(150, 100));
        s.Editor.UseWire();
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp1, "1"));
        s.Editor.PointerDown(PinPosition(s.Editor, s.Lamp2, "1"));
        var lamp1Symbol = s.Store.Current.Sheets[Sheet1].Symbols.Values.Single(x => x.DeviceId == s.Lamp1).Id;

        s.Editor.State.ReplaceSelection([RenderOwner.Of(lamp1Symbol)]);
        Assert.True(s.Editor.DeleteSelection(withDevices: false));
        Assert.True(s.Store.Current.Devices.ContainsKey(s.Lamp1));
        Assert.Single(s.Store.Current.Wires);

        s.Store.Undo();
        s.Editor.State.ReplaceSelection([RenderOwner.Of(lamp1Symbol)]);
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
        s.Store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 2, TemplateId = SheetTemplateDefaults.A3LandscapeId }));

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
        var splice = Assert.Single(document.Devices.Values, d => d.PartId == Dcad.Core.Library.BuiltInParts.Splice);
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
        var splice = Assert.Single(document.Devices.Values, d => d.PartId == Dcad.Core.Library.BuiltInParts.Splice);
        Assert.Equal(3, splice.DynamicPinCount);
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
}
