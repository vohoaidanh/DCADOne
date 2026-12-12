// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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

/// <summary>U3.4 through the page editor: the wire tool's flow (WR-06, WR-14) and its options (SC-TOOL-01).</summary>
public sealed class WireToolFlowTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Setup(DocumentStore Store, SheetEditorViewModel Editor, WireDefaults Defaults, DeviceId E1, DeviceId E2, DeviceId E3, List<string> Questions);

    private static Setup NewSetup()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UnixEpoch), new CommandContext(TestParts.Catalog));
        store.Execute(new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        var ids = new List<DeviceId>();
        var x = 50.0;
        foreach (var tag in new[] { "E1", "E2", "E3" })
        {
            var device = new Device { Id = DeviceId.New(), Tag = tag, Parts = DeviceParts.Only(TestParts.Lamp.Id) };
            store.Execute(new AddDevice(device));
            store.Execute(new PlaceSymbol(Page, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device.Id, Position = new Point2(x, 100) }));
            ids.Add(device.Id);
            x += 100;
        }

        var defaults = new WireDefaults();
        var questions = new List<string>();
        var editor = new SheetEditorViewModel(store, Page, defaults);
        return new Setup(store, editor, defaults, ids[0], ids[1], ids[2], questions);
    }

    private static Point2 Pin(Setup s, DeviceId device, string pin)
    {
        var symbol = s.Store.Current.Sheets[Page].Symbols.Values.First(y => y.DeviceId == device);
        return s.Editor.Scene.Items.OfType<PinMarkerRenderItem>().First(m => m.Owner == EntityRef.Of(symbol.Id) && m.Pin.Pin == pin).Position;
    }

    private static void Draw(Setup s, Point2 from, Point2 to)
    {
        s.Editor.PointerDown(from);
        s.Editor.PointerDown(to);
    }

    [Fact]
    public void ANewWire_IsAuto_AndTheToolStays()
    {
        var s = NewSetup();
        s.Editor.UseWire();

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E2, "2"), Pin(s, s.E3, "1"));

        var graphics = s.Store.Current.Sheets[Page].WireGraphics.Values.ToList();
        Assert.Equal(2, graphics.Count);
        Assert.All(graphics, g => Assert.Equal(WireRouting.Auto, g.Routing));
        Assert.All(graphics, g => Assert.Empty(g.Vertices));
        Assert.IsType<WireTool>(s.Editor.ActiveTool);
    }

    [Fact]
    public void NotContinuous_TheToolEndsWithTheWire()
    {
        var s = NewSetup();
        s.Defaults.Continuous = false;
        s.Editor.UseWire();

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));

        Assert.IsType<SelectTool>(s.Editor.ActiveTool);
    }

    [Fact]
    public void Esc_CancelsTheWireFirst_ASecondLeavesTheTool()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        s.Editor.PointerDown(Pin(s, s.E1, "2"));

        s.Editor.Cancel();
        Assert.IsType<WireTool>(s.Editor.ActiveTool);
        Assert.False(((WireTool)s.Editor.ActiveTool).IsRouting);
        Assert.Null(s.Editor.State.ToolPreview);

        s.Editor.Cancel();
        Assert.IsType<SelectTool>(s.Editor.ActiveTool);
    }

    [Fact]
    public void Backspace_IsTheToolsOnlyWhileAWireIsBeingDrawn()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        Assert.False(s.Editor.WireRemoveVia());

        s.Editor.PointerDown(Pin(s, s.E1, "2"));
        Assert.True(s.Editor.WireRemoveVia());

        s.Editor.UseSelect();
        Assert.False(s.Editor.WireRemoveVia());
        Assert.False(s.Editor.WireFlipBend());
    }

    [Fact]
    public void TheOptions_FollowTheTool()
    {
        var s = NewSetup();
        Assert.Null(s.Editor.WireOptions);

        s.Editor.UseWire();
        var options = Assert.IsType<WireToolOptionsViewModel>(s.Editor.WireOptions);
        Assert.Contains("mm²", options.Csa, StringComparison.Ordinal);
        Assert.Contains("1", options.Number, StringComparison.Ordinal);

        s.Editor.UseSelect();
        Assert.Null(s.Editor.WireOptions);
    }

    [Fact]
    public void TheOptions_GoIntoTheNextWire()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        var options = s.Editor.WireOptions!;

        options.Csa = "2.5 mm²";
        options.Colour = "RD";
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));

        var wire = Assert.Single(s.Store.Current.Wires.Values);
        Assert.Equal(2.5, wire.CsaMm2);
        Assert.Equal("RD", wire.Color);
    }

    [Fact]
    public void TheFirstBend_OptionAndSpace_AreOneSetting()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        var options = s.Editor.WireOptions!;
        var horizontal = options.FirstBend;

        Assert.True(s.Editor.WireFlipBend());

        Assert.NotEqual(horizontal, options.FirstBend);
        Assert.False(((WireTool)s.Editor.ActiveTool).HorizontalFirst);
    }

    [Fact]
    public void ASecondWire_Allowed_IsAskedNothing()
    {
        var s = NewSetup();
        s.Defaults.SecondWire = SecondWireMode.Allow;
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E3, "1"));

        Assert.Empty(s.Questions);
        Assert.Equal(2, s.Store.Current.Wires.Count);
    }

    [Fact]
    public void ASecondWire_SpliceMode_SplicesWithoutAsking()
    {
        var s = NewSetup();
        s.Defaults.SecondWire = SecondWireMode.Splice;
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E3, "1"));

        Assert.Empty(s.Questions);
        Assert.Single(s.Store.Current.Devices.Values, d => ConnectionDevices.Is(d, FunctionTypes.Splice));
    }

    [Fact]
    public void ASecondWiresSplice_SitsClearOfThePin_ThoughTheWireStartsWithAStub()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, _) => s.Editor.AnswerSecondWire("S");
        s.Editor.UseWire();
        var pin = Pin(s, s.E1, "1"); // leaves away from the wire it gets, so that wire starts with a stub

        Draw(s, pin, Pin(s, s.E2, "1"));
        Draw(s, pin, Pin(s, s.E3, "1"));

        var splice = s.Store.Current.Devices.Values.Single(d => ConnectionDevices.Is(d, FunctionTypes.Splice));
        var symbol = s.Store.Current.Sheets[Page].Symbols.Values.Single(y => y.DeviceId == splice.Id);
        Assert.Equal(new Point2(pin.X, pin.Y - 2.5), symbol.Position); // 7.5 mm along: out 2.5, down 2.5, back 2.5
    }

    [Fact]
    public void AClickOnAWire_OffersASplice_AndYesStartsANewWireThere()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var path = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var onWire = new Point2((path[0].X + path[1].X) / 2, path[0].Y);

        s.Editor.PointerDown(onWire);

        Assert.Single(s.Questions);
        Assert.Equal(2 + 1, s.Store.Current.Devices.Count);

        s.Editor.AnswerSecondWire("Y");

        Assert.Single(s.Store.Current.Devices.Values, d => ConnectionDevices.Is(d, FunctionTypes.Splice));
        Assert.True(((WireTool)s.Editor.ActiveTool).IsRouting);
    }

    [Fact]
    public void AClickOnAWire_No_IsAViaPointWhileDrawing()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var path = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        var onWire = new Point2((path[0].X + path[1].X) / 2, path[0].Y);
        s.Editor.PointerDown(Pin(s, s.E2, "2"));

        s.Editor.PointerDown(onWire);
        s.Editor.AnswerSecondWire("N");
        s.Editor.PointerDown(Pin(s, s.E3, "1"));

        Assert.DoesNotContain(s.Store.Current.Devices.Values, d => ConnectionDevices.Is(d, FunctionTypes.Splice));
        Assert.Equal(2, s.Store.Current.Wires.Count);
        Assert.Contains(s.Store.Current.Sheets[Page].WireGraphics.Values, g => g.Routing == WireRouting.Manual);
    }

    [Fact]
    public void AClickOnAWire_Yes_EndsTheWireBeingDrawnOnTheSplice()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var path = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        s.Editor.PointerDown(Pin(s, s.E3, "1"));

        s.Editor.PointerDown(new Point2((path[0].X + path[1].X) / 2, path[0].Y));
        s.Editor.AnswerSecondWire("Y");

        Assert.False(((WireTool)s.Editor.ActiveTool).IsRouting);
        var splice = s.Store.Current.Devices.Values.Single(d => ConnectionDevices.Is(d, FunctionTypes.Splice));
        Assert.Contains(s.Store.Current.Wires.Values, w => w.A.Device == s.E3 && w.B == new PinRef(splice.Id, "P", "3"));
    }

    [Fact]
    public void AnUnansweredSpliceQuestion_DoesNotTakeTheAnswerToALaterOne()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var path = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        s.Editor.PointerDown(new Point2((path[0].X + path[1].X) / 2, path[0].Y)); // asks; left unanswered

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E3, "1")); // asks about the second wire
        s.Editor.AnswerSecondWire("C");

        Assert.DoesNotContain(s.Store.Current.Devices.Values, d => ConnectionDevices.Is(d, FunctionTypes.Splice));
        Assert.Single(s.Store.Current.Wires.Values);
    }

    [Fact]
    public void AnAnswerAfterTheToolChanged_DoesNothing()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var path = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;
        s.Editor.PointerDown(new Point2((path[0].X + path[1].X) / 2, path[0].Y));

        s.Editor.UseSelect();
        s.Editor.AnswerSecondWire("Y");

        Assert.DoesNotContain(s.Store.Current.Devices.Values, d => ConnectionDevices.Is(d, FunctionTypes.Splice));
        Assert.False(((SelectTool)s.Editor.ActiveTool).IsInGesture);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("S")]
    public void NotContinuous_TheToolEndsWithAWireThatWasAskedAbout(string answer)
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        s.Defaults.Continuous = false;

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E3, "1"));
        Assert.IsType<WireTool>(s.Editor.ActiveTool);
        s.Editor.AnswerSecondWire(answer);

        Assert.IsType<SelectTool>(s.Editor.ActiveTool);
    }

    [Fact]
    public void ADocumentChangeElsewhere_DropsTheWireBeingDrawn()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        s.Editor.PointerDown(Pin(s, s.E1, "2"));

        s.Store.Execute(new RenameSheet(Page, "Power"));

        Assert.False(((WireTool)s.Editor.ActiveTool).IsRouting);
        Assert.Null(s.Editor.State.ToolPreview);
    }

    [Fact]
    public void TheOptions_FollowTheDocument()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        var options = s.Editor.WireOptions!;
        var changed = new List<string?>();
        options.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));

        Assert.Contains(nameof(WireToolOptionsViewModel.Number), changed);
        Assert.Contains("2", options.Number, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOptions_OfAnEndedTool_NoLongerFollowTheDefaults()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        var options = s.Editor.WireOptions!;
        var changed = 0;
        options.PropertyChanged += (_, _) => changed++;

        s.Editor.UseSelect();
        s.Defaults.LastColor = "RD";

        Assert.Equal(0, changed);
    }

    [Fact]
    public void TheOptions_ListWhatTheRibbonLists()
    {
        var s = NewSetup();
        s.Defaults.LastCsaMm2 = 50;
        s.Editor.UseWire();
        var options = s.Editor.WireOptions!;

        Assert.Contains(options.Csa, options.Csas);
    }

    [Fact]
    public void TheFirstBend_OutlivesTheTool()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        s.Editor.WireFlipBend();

        s.Editor.UseSelect();
        s.Editor.UseWire();

        Assert.False(((WireTool)s.Editor.ActiveTool).HorizontalFirst);
        Assert.Equal(SchematicStrings.ToolOptionVertical, s.Editor.WireOptions!.FirstBend);
    }

    [Fact]
    public void WithoutAPromptToAsk_AClickOnAWire_IsAPlainClick()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var path = s.Editor.Scene.Items.OfType<WireRenderItem>().Single().Points;

        s.Editor.PointerDown(new Point2((path[0].X + path[1].X) / 2, path[0].Y));

        Assert.False(((WireTool)s.Editor.ActiveTool).IsRouting);
    }

    [Fact]
    public void ResetRouting_BringsAReshapedWireBack_OneUndoStep()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        var graphic = s.Store.Current.Sheets[Page].WireGraphics.Values.Single();
        s.Store.Execute(new SetWireRouting(Page, [graphic.Id], WireRouting.Manual, [new Point2(100, 110), new Point2(120, 110)]));
        s.Editor.UseSelect();
        s.Editor.State.ReplaceSelection([EntityRef.Of(graphic.WireId)]);
        var steps = s.Store.UndoSteps.Count;

        Assert.True(s.Editor.ResetRouting(wholePage: false));

        var after = s.Store.Current.Sheets[Page].WireGraphics[graphic.Id];
        Assert.Equal(WireRouting.Auto, after.Routing);
        Assert.Empty(after.Vertices);
        Assert.Equal(steps + 1, s.Store.UndoSteps.Count);
        Assert.False(s.Editor.ResetRouting(wholePage: false)); // nothing left to reset
    }

    [Fact]
    public void ResetRouting_WholePage_TakesEveryManualWire_AndLeavesTheSelectionOutOfIt()
    {
        var s = NewSetup();
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E2, "2"), Pin(s, s.E3, "1"));
        var graphics = s.Store.Current.Sheets[Page].WireGraphics.Keys.ToList();
        foreach (var id in graphics)
        {
            s.Store.Execute(new SetWireRouting(Page, [id], WireRouting.Manual));
        }

        Assert.False(s.Editor.ResetRouting(wholePage: false));
        Assert.True(s.Editor.ResetRouting(wholePage: true));

        Assert.All(s.Store.Current.Sheets[Page].WireGraphics.Values, g => Assert.Equal(WireRouting.Auto, g.Routing));
    }

    [Fact]
    public void ReconnectingOntoAPinWithAWire_AsksFirst()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E2, "2"), Pin(s, s.E3, "1"));
        var first = s.Store.Current.Wires.Values.Single(w => w.A.Device == s.E1);
        s.Editor.UseSelect();
        s.Editor.State.ReplaceSelection([EntityRef.Of(first.Id)]);
        var end = s.Editor.Scene.Items.OfType<WireRenderItem>().Single(w => w.Owner == EntityRef.Of(first.Id)).Points[^1];

        s.Editor.PointerDown(end);
        s.Editor.PointerMove(new Point2(end.X, end.Y + 30));
        s.Editor.PointerUp(Pin(s, s.E3, "1"));

        Assert.Single(s.Questions);
        Assert.Equal(s.E2, s.Store.Current.Wires[first.Id].B.Device); // nothing moved yet

        s.Editor.AnswerSecondWire("C");
        Assert.Equal(s.E2, s.Store.Current.Wires[first.Id].B.Device);
    }

    [Fact]
    public void ReconnectingOntoAPinWithAWire_Allowed_Moves()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, _) => s.Editor.AnswerSecondWire("A");
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E2, "2"), Pin(s, s.E3, "1"));
        var first = s.Store.Current.Wires.Values.Single(w => w.A.Device == s.E1);
        s.Editor.UseSelect();
        s.Editor.State.ReplaceSelection([EntityRef.Of(first.Id)]);
        var end = s.Editor.Scene.Items.OfType<WireRenderItem>().Single(w => w.Owner == EntityRef.Of(first.Id)).Points[^1];

        s.Editor.PointerDown(end);
        s.Editor.PointerMove(new Point2(end.X, end.Y + 30));
        s.Editor.PointerUp(Pin(s, s.E3, "1"));

        Assert.Equal(s.E3, s.Store.Current.Wires[first.Id].B.Device);
    }

    private static (Setup S, Wire First) AReconnectBeingAsked()
    {
        var s = NewSetup();
        s.Editor.SecondWireQuestion += (_, q) => s.Questions.Add(q);
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "2"), Pin(s, s.E2, "1"));
        Draw(s, Pin(s, s.E2, "2"), Pin(s, s.E3, "1"));
        var first = s.Store.Current.Wires.Values.Single(w => w.A.Device == s.E1);
        s.Editor.UseSelect();
        s.Editor.State.ReplaceSelection([EntityRef.Of(first.Id)]);
        var end = s.Editor.Scene.Items.OfType<WireRenderItem>().Single(w => w.Owner == EntityRef.Of(first.Id)).Points[^1];
        s.Editor.PointerDown(end);
        s.Editor.PointerMove(new Point2(end.X, end.Y + 30));
        s.Editor.PointerUp(Pin(s, s.E3, "1"));
        Assert.Single(s.Questions);
        return (s, first);
    }

    [Fact]
    public void AnUnansweredReconnect_EndsWithTheNextPress()
    {
        var (s, first) = AReconnectBeingAsked();

        s.Editor.PointerDown(new Point2(10, 10));
        s.Editor.PointerUp(new Point2(10, 10));
        s.Editor.AnswerSecondWire("A");

        Assert.Equal(s.E2, s.Store.Current.Wires[first.Id].B.Device);
    }

    [Fact]
    public void AnUnansweredReconnect_EndsWithAChangeOfTheDocument()
    {
        var (s, first) = AReconnectBeingAsked();

        s.Store.Undo();
        s.Editor.AnswerSecondWire("A");

        Assert.False(s.Store.Current.Wires.TryGetValue(first.Id, out var wire) && wire.B.Device == s.E3);
    }

    [Fact]
    public void AnUnansweredReconnect_DoesNotTakeTheAnswerOfALaterQuestion()
    {
        var (s, first) = AReconnectBeingAsked();

        s.Editor.Cancel();
        s.Editor.UseWire();
        Draw(s, Pin(s, s.E1, "1"), Pin(s, s.E3, "1"));
        Assert.Equal(2, s.Questions.Count);
        var wires = s.Store.Current.Wires.Count;
        s.Editor.AnswerSecondWire("A");

        Assert.Equal(s.E2, s.Store.Current.Wires[first.Id].B.Device);
        Assert.Equal(wires + 1, s.Store.Current.Wires.Count);
    }

}
