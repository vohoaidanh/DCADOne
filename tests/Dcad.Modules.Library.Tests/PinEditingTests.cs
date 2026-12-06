// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 e: one pin concept (D-85) - the pin tool, mapping by clicking, renames that follow, the pin
/// table (paste, patterns, bulk rename), property texts and links (CE-13…CE-15, §5, §6).</summary>
public sealed class PinEditingTests
{
    private const ToolModifiers None = ToolModifiers.None;

    /// <summary>K-02: a valve with no pins yet and an own drawing with a 10 × 5 body.</summary>
    private static PartEditorViewModel Valve()
    {
        var host = new TestHost(Samples.Service());
        var part = Samples.Part("acme/sv-12", "SV-12", "ACME", ProductGroupId.Actuator, pins: 0, source: "user.local") with { ConnectionPoints = [] };
        var session = new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local"), isNew: true);
        var id = FunctionEdits.OwnSymbolId(part, "symbol");
        session.Apply(FunctionEdits.DrawNew("symbol", id, "Valve"));
        session.Apply(SymbolEdits.Add(session.Symbols[id], new RectanglePrimitive(new Point2(-5, -2.5), new Point2(5, 2.5)), "rectangle"));
        return new PartEditorViewModel(host, session);
    }

    private static void Click(PartEditorViewModel editor, double x, double y)
    {
        editor.PointerPressed(new Point2(x, y), None, 1, 0.5);
        editor.PointerReleased(new Point2(x, y), None);
    }

    [Fact]
    public void ThePinTool_OnAnOwnDrawing_MakesTheSymbolPin_ThePartPin_AndTheMap_InOneStep()
    {
        var editor = Valve();
        editor.KeyPressed("N", None);

        Click(editor, -10, 0.4);
        Click(editor, 10, 0);

        var symbol = editor.CurrentFunction!.Symbol!;
        Assert.Equal([("1", new Point2(-10, 0), Direction.Left), ("2", new Point2(10, 0), Direction.Right)], symbol.Pins.Select(p => (p.Id, p.Position, p.Outward)));
        Assert.Contains(symbol.Graphics, g => g is LinePrimitive { Pin: "1" } stub && stub.To == new Point2(-7.5, 0));
        Assert.Equal(["1", "2"], editor.Session.Draft.ConnectionPoints.Single(p => p.Id == "P").Pins.Select(p => p.Id));
        Assert.Equal(new LocalPinRef("P", "2"), editor.Session.Draft.Functions[0].Points["2"]);
        Assert.Equal(["1", "2"], editor.Pins.Select(r => r.Pin)); // the table shows them at once
        editor.Undo();
        Assert.Single(editor.CurrentFunction!.Symbol!.Pins);
    }

    [Fact]
    public void RenamingAPin_InProperties_FollowsIntoTheLinks_TheMaps_AndTheOwnDrawing()
    {
        var editor = Valve();
        editor.KeyPressed("N", None);
        Click(editor, -10, 0);
        Click(editor, 10, 0);
        editor.Session.Apply(PinEdits.Link(new("P", "1"), new("P", "2"), InternalLinkKind.Load));
        editor.SetTool(PartEditorViewModel.SelectTool);
        editor.SelectedPinRow = editor.Pins.Single(r => r.Pin == "2");

        var section = Assert.IsType<PinSection>(editor.VisibleSections[0]);
        section.Fields.Single(f => f.Key == "partPin").Value = "B";

        var part = editor.Session.Draft;
        Assert.Equal(["1", "B"], part.ConnectionPoints[0].Pins.Select(p => p.Id));
        Assert.Equal(new LocalPinRef("P", "B"), part.InternalLinks.Single().B);
        Assert.Equal(new LocalPinRef("P", "B"), part.Functions[0].Points["B"]);
        Assert.Contains(editor.CurrentFunction!.Symbol!.Pins, p => p.Id == "B");
        Assert.Contains(editor.CurrentFunction.Symbol.Graphics, g => g.Pin == "B");
    }

    [Fact]
    public void AnUnmappedPointOfASharedDrawing_IsMappedByClickingIt_AndChoosingThePartPin()
    {
        var library = Samples.Service();
        var coil = new LibrarySymbol
        {
            Id = SymbolRef.Parse("dcad.iec/relay-coil"),
            SourceLibrary = "dcad.base",
            Pins = [new LibrarySymbolPin("A1", new Point2(0, 7.5), Direction.Up), new LibrarySymbolPin("A2", new Point2(0, -7.5), Direction.Down)],
        };
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [coil]);
        var host = new TestHost(library);
        var relay = Samples.Part("acme/r", "R", "ACME", ProductGroupId.Relay, 0, source: "user.local") with
        {
            ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "85" }, new PinDef { Id = "86" }] }],
            Functions = [new PartFunction { Id = "coil", Type = FunctionTypes.BlackBox, Symbol = coil.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("A2", new("P", "85"))]) }],
        };
        var editor = new PartEditorViewModel(host, new PartEditSession(relay, PartEditorOpening.TargetOf(host, "user.local")));

        editor.CanvasClicked(new Point2(0, 7.5), 0.5); // A1, drawn as ? until mapped
        var section = Assert.IsType<PinSection>(editor.VisibleSections[0]);
        var drawnAs = section.Fields.Single(f => f.Key == "drawnAs");
        drawnAs.SelectedChoice = drawnAs.Choices!.Single(c => c.Value == "P.86");

        Assert.Equal(new LocalPinRef("P", "86"), editor.Session.Draft.Functions[0].Points["A1"]);
        Assert.Equal(coil.Id, editor.Session.Draft.Functions[0].Symbol); // the shared drawing itself is untouched
    }

    [Fact]
    public void APastedPinList_AddsAndUpdatesInOneStep_ABadCellPastesNothing()
    {
        var editor = Valve();

        editor.PastePins("1\tSupply\tPower\t10\t1.5\n2\tGround\tGround\n3\tCAN high\tCanH");

        var pins = editor.Session.Draft.ConnectionPoints.Single(p => p.Id == "P").Pins;
        Assert.Equal(["1", "2", "3"], pins.Select(p => p.Id));
        Assert.Equal((PinFunction.Power, 10.0, 1.5), (pins[0].Function, pins[0].MaxCurrentA!.Value, pins[0].RecommendedCsaMm2!.Value));
        Assert.Equal(PinFunction.CanH, pins[2].Function);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.StepPastePins, 3), editor.UndoDescription);

        editor.PastePins("4\tx\tNoSuchFunction");
        Assert.Equal(3, editor.Session.Draft.ConnectionPoints[0].Pins.Count);
        Assert.True(editor.IsError);
    }

    [Fact]
    public void Patterns_GiveTheIds_AndABulkRenameIsOneStep()
    {
        Assert.Equal(["A1", "A2", "A3"], PinEdits.Pattern("A{n}", 3));
        Assert.Equal(["1", "2", "3", "4"], PinEdits.Pattern("1..4", 0));
        Assert.Equal(["X1.A", "X1.B"], PinEdits.Pattern("X1.{a}", 2));
        Assert.Null(PinEdits.Pattern("X1", 3));

        var editor = Valve();
        editor.Session.Apply(PinEdits.AddPins("P", PinEdits.Pattern("X{n}", 3)!));
        editor.Session.Apply(PinEdits.RenameAll("X", "X1."));

        Assert.Equal(["X1.1", "X1.2", "X1.3"], editor.Session.Draft.ConnectionPoints[0].Pins.Select(p => p.Id));
    }

    [Fact]
    public void PropertyTexts_ArePlacedOnThePinGrid_OneByOne_TagFirst()
    {
        var editor = Valve();
        editor.KeyPressed("K", None);

        Click(editor, -5.1, 6.1);
        Click(editor, 6, -6);

        var anchors = editor.CurrentFunction!.Symbol!.Anchors;
        Assert.Equal([(SymbolAnchorNames.Tag, new Point2(-5, 5)), (SymbolAnchorNames.Description, new Point2(5, -5))], anchors.Select(a => (a.Name, a.Point)));
        Assert.Contains(editor.Scene.Items, i => i is Dcad.Canvas.Rendering.TextRenderItem { Text: "-M1" }); // the tag's sample value
    }

    [Fact]
    public void TheLinkTool_ClicksTwoConnectionPoints()
    {
        var editor = Valve();
        editor.KeyPressed("N", None);
        Click(editor, -10, 0);
        Click(editor, 10, 0);

        editor.KeyPressed("I", None);
        Click(editor, -10, 0);
        Click(editor, 10, 0);

        var link = Assert.Single(editor.Session.Draft.InternalLinks);
        Assert.Equal((new LocalPinRef("P", "1"), new LocalPinRef("P", "2"), InternalLinkKind.Short), (link.A, link.B, link.Kind));
    }

    [Fact]
    public void MovingAPin_TakesItsStubAlong()
    {
        var editor = Valve();
        editor.KeyPressed("N", None);
        Click(editor, -10, 0);
        var symbol = editor.CurrentFunction!.Symbol!;

        editor.Session.Apply(SymbolEdits.Move(symbol, SymbolItems.Of(pins: ["1"]), new Point2(0, -5)));

        var stub = Assert.Single(editor.CurrentFunction!.Symbol!.Graphics.OfType<LinePrimitive>(), g => g.Pin == "1");
        Assert.Equal((new Point2(-10, -5), new Point2(-7.5, -5)), (stub.From, stub.To));
    }

    [Fact]
    public void RenamingAPin_ThatAnOwnDrawingDrawsInTwoRoles_ReKeysBothMaps()
    {
        var editor = Valve();
        editor.KeyPressed("N", None);
        Click(editor, -10, 0);
        var own = editor.CurrentFunction!.SymbolId;
        var first = editor.Session.Draft.Functions[0];
        editor.Session.Apply(new ComponentEdit("second role", d => d.WithPart(d.Part with { Functions = [.. d.Part.Functions, first with { Id = "second" }] })));

        editor.Session.Apply(PinEdits.Rename(editor.Session.Draft, new("P", "1"), "A")!);

        Assert.All(editor.Session.Draft.Functions, m => Assert.Equal(new LocalPinRef("P", "A"), m.Points["A"]));
        Assert.Equal(["A"], editor.Session.Symbols[own].Pins.Select(p => p.Id));
    }

    [Fact]
    public void CR15_ThePastedIoKindAndChannel_MakeThePinsChannels_ShownInTheTable()
    {
        var editor = Valve();

        editor.PastePins("1\tKL30\tPower\t\t\tPWR\n2\tOUT1\t\t\t\tHS\tHS_03\n3\tIN1\t\t\t\tDigitalIn\tDI_01");

        var pins = editor.Session.Draft.ConnectionPoints.Single(p => p.Id == "P").Pins;
        Assert.Equal((IoKind.HighSideOut, "HS_03"), (pins[1].Io!.Kind, pins[1].Io!.ChannelName));
        Assert.Equal(IoKind.DigitalIn, pins[2].Io!.Kind);
        Assert.Equal(("HS", "HS_03"), (editor.Pins[1].Io, editor.Pins[1].Channel));

        editor.PastePins("2\t\t\t\t\t-");
        Assert.Null(editor.Session.Draft.ConnectionPoints.Single(p => p.Id == "P").Pins[1].Io);
        editor.PastePins("4\tx\t\t\t\tSPEAKER");
        Assert.True(editor.IsError);
        Assert.Equal(3, editor.Session.Draft.ConnectionPoints.Single(p => p.Id == "P").Pins.Count);
    }

    [Fact]
    public void CR15_ThePinsProperties_SetTheIoKindAndChannel_AndTheBoxPutsOutputsRight()
    {
        var editor = Valve();
        editor.PastePins("1\tA\n2\tB");
        editor.SelectedPinRow = editor.Pins.Single(r => r.Pin == "1");
        var section = Assert.IsType<PinSection>(editor.VisibleSections[0]);

        section.Fields.Single(f => f.Key == "ioKind").Value = "HS";
        section.Fields.Single(f => f.Key == "channel").Value = "HS_01";
        editor.SelectedPinRow = editor.Pins.Single(r => r.Pin == "2");
        Assert.IsType<PinSection>(editor.VisibleSections[0]).Fields.Single(f => f.Key == "ioKind").Value = "DI";
        editor.GenerateBox();

        Assert.Equal((IoKind.HighSideOut, "HS_01"), (editor.Session.Draft.ConnectionPoints[0].Pins[0].Io!.Kind, editor.Session.Draft.ConnectionPoints[0].Pins[0].Io!.ChannelName));
        var symbol = editor.CurrentFunction!.Symbol!;
        Assert.Equal(Direction.Right, symbol.Pins.Single(p => p.Id == "1").Outward); // the output
        Assert.Equal(Direction.Left, symbol.Pins.Single(p => p.Id == "2").Outward);  // the input
    }

    [Fact]
    public void ThePinTool_OnADrawingThePartDoesNotOwn_PlacesThePinOnItsOwnCopy()
    {
        var library = Samples.Service();
        var lamp = new LibrarySymbol { Id = SymbolRef.Parse("dcad.iec/lamp"), SourceLibrary = "dcad.base", Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left)] };
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [lamp]);
        var host = new TestHost(library);
        var session = new PartEditSession(Samples.Part("user/lamp", "L1", "ACME", ProductGroupId.Lamp, source: "user.local"), PartEditorOpening.TargetOf(host, "user.local"));
        session.Apply(FunctionEdits.UseSymbol("lamp", lamp));
        var editor = new PartEditorViewModel(host, session);

        editor.KeyPressed("N", None);
        Assert.Equal(PartEditorViewModel.PinMode, editor.ActiveTool); // D-96: not refused
        editor.PointerPressed(new Point2(10, 0), None, 1, 0.5);
        editor.PointerReleased(new Point2(10, 0), None);

        Assert.Equal(DrawingSource.Own, editor.CurrentFunction!.Source);
        Assert.Equal(2, editor.CurrentFunction.Symbol!.Pins.Count);
        Assert.Single(lamp.Pins);
    }
}
