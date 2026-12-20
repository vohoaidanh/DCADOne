// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>
/// CR-50: one placed symbol may be a box that draws several functions of its device (EPLAN's PLC box). What a channel is stays on the
/// device; a function is still drawn once, alone or in one box.
/// </summary>
public sealed class ChannelBoxTests
{
    private const int Ecu = 1;
    private const int Lamp = 2;

    private static readonly LibrarySymbol OutSymbol = Symbol("dcad.iec/io-out-hs", TestParts.HighSide, "Q");

    private static readonly LibrarySymbol InSymbol = Symbol("dcad.iec/io-in-ai", TestParts.AnalogIn, "I");

    private static readonly InMemoryPartCatalog Catalog = new([TestParts.Ecu, TestParts.Lamp], [OutSymbol, InSymbol], functionTypes: TestParts.IoBlocks);

    private static LibrarySymbol Symbol(string id, FunctionDefinition block, string pin) => new()
    {
        Id = SymbolRef.Parse(id),
        Function = block.Id,
        Pins = [new LibrarySymbolPin(pin, Point2.Origin, Direction.Up)],
    };

    private static SymbolInstance Box(int n, params string[] functions) =>
        new() { Id = Sym(n), DeviceId = D(Ecu), Position = new Point2(50, 200), Box = [.. functions.Select(f => new BoxFunction(f))] };

    private static SymbolInstance Single(int n, string function, double x = 150) =>
        new() { Id = Sym(n), DeviceId = D(Ecu), Function = function, Position = new Point2(x, 100) };

    private static ProjectDocument Project() => Empty()
        .Run(new AddSheet(NewSheet(1, 1)), Catalog)
        .Run(new AddSheet(NewSheet(2, 2)), Catalog)
        .Run(new AddDevice(NewDevice(Ecu, "A1", TestParts.Ecu.Id)), Catalog)
        .Run(new AddDevice(NewDevice(Lamp, "E1", TestParts.Lamp.Id)), Catalog);

    /// <summary>A wire from the ECU's pin to the lamp, drawn on page 1 from <paramref name="symbol"/> off-sheet, shaped by hand.</summary>
    private static ProjectDocument Wired(ProjectDocument document, int symbol, string pin) => document
        .Run(new AddWire(NewWire(1, "1", Pin(Ecu, "X1", pin), new PinRef(D(Lamp), TestParts.Lamp.ConnectionPoints[0].Id, TestParts.Lamp.ConnectionPoints[0].Pins[0].Id))), Catalog)
        .Run(new AddWireGraphic(S(1), new WireGraphic
        {
            Id = Gr(1),
            WireId = W(1),
            Start = new PinGraphicAnchor(Sym(symbol), new LocalPinRef("X1", pin)),
            End = new OffSheetAnchor(new Point2(300, 50), Direction.Right),
            Routing = WireRouting.Manual,
            Vertices = [new Point2(200, 50)],
        }), Catalog);

    private static SymbolDef Drawn(ProjectDocument document, int symbol)
    {
        var instance = document.Sheets.Values.SelectMany(s => s.Symbols.Values).Single(s => s.Id == Sym(symbol));
        return SymbolResolver.ForInstance(document, Catalog, TestParts.Ecu, instance)!;
    }

    private static Point2 At(SymbolDef drawing, string pin) => drawing.PinAnchors.Single(a => a.Pin.Pin == pin).Position;

    [Fact]
    public void ABox_ShowsThePinsOfItsFunctions_InputsLeft_OutputsRight_OnTheGrid()
    {
        var document = Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1", "out2")), Catalog);
        var drawing = Drawn(document, 1);

        Assert.Equal(["3", "1", "2"], drawing.PinAnchors.Select(a => a.Pin.Pin));
        Assert.Equal([Direction.Left, Direction.Right, Direction.Right], drawing.PinAnchors.Select(a => a.Outward));
        Assert.True(drawing.IsPartial);
        Assert.Equal(ChannelBox.RowMm, At(drawing, "1").Y - At(drawing, "2").Y, 9);
        Assert.All(drawing.PinAnchors, a => Assert.Equal((0, 0), (Math.Abs(a.Position.X % 2.5), Math.Abs(a.Position.Y % 2.5))));
    }

    [Fact]
    public void ABoxGivenMoreChannels_KeepsThePinsItHasWhereTheyAre()
    {
        var before = Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1")), Catalog);
        var after = before.Run(new SetBox(S(1), Sym(1), [new("in3"), new("out1"), new("can"), new("out2")]), Catalog);

        Assert.Equal(At(Drawn(before, 1), "3"), At(Drawn(after, 1), "3"));
        Assert.Equal(At(Drawn(before, 1), "1"), At(Drawn(after, 1), "1"));
        Assert.Equal(5, Drawn(after, 1).PinAnchors.Count);
    }

    [Fact]
    public void AChannel_GoesToTheSideItIsGiven()
    {
        var document = Project().Run(new PlaceBox(S(1), Box(1) with { Box = [new("in3", BoxSide.Right), new("can", BoxSide.Bottom)] }), Catalog);

        Assert.Equal([Direction.Right, Direction.Down, Direction.Down], Drawn(document, 1).PinAnchors.Select(a => a.Outward));
    }

    [Fact]
    public void TheBox_WritesTheTagThePart_AndEachChannelWithItsSignal()
    {
        var document = Project().Run(new PlaceBox(S(1), Box(1, "in3", "can")), Catalog);
        var device = document.Devices[D(Ecu)];
        document = document.Run(new SetFunction(D(Ecu), "in3", device.Functions["in3"] with { Signal = "PUMP_P" }), Catalog);
        device = document.Devices[D(Ecu)];
        var box = document.Sheets[S(1)].Symbols[Sym(1)];
        string Text(string field) => SymbolTextFields.Text(document, Catalog, TestParts.Ecu, device, box, field);

        Assert.Equal("CH3", Text(TextField.Channel("in3", ChannelFact.Name)));
        Assert.Equal("PUMP_P", Text(TextField.Channel("in3", ChannelFact.Signal)));
        Assert.Equal("CAN", Text(TextField.Channel("can", ChannelFact.Kind)));
        Assert.Contains(TextField.Channel("in3", ChannelFact.Signal), SymbolTextFields.Of(document, Catalog, TestParts.Ecu, device, box));
        Assert.DoesNotContain(TextField.Channel("can", ChannelFact.Signal), SymbolTextFields.Of(document, Catalog, TestParts.Ecu, device, box));
        Assert.Equal("CAN high", Text(TextField.PinName(new("X1", "4")))); // a channel of several pins says which pin
        Assert.Equal("3", Text(TextField.PinNumber(new("X1", "3"))));
        Assert.All(
            [TextField.Tag, TextField.Part, TextField.PinName(new("X1", "4")), TextField.Channel("in3", ChannelFact.Name)],
            f => Assert.True(SymbolTextFields.IsShown(document, Catalog, TestParts.Ecu, box, f)));
        Assert.DoesNotContain(TextField.Value, SymbolTextFields.Of(document, Catalog, TestParts.Ecu, device, box));
    }

    [Fact]
    public void OneChannel_IsACard_ItsPinDown_OrTheWayItIsTurned()
    {
        var card = ChannelBox.Card(Single(1, "out1"));
        Assert.Equal(((string?)null, 1, (BoxSide?)null), (card.Function, card.Box.Count, card.Box[0].Side));
        var document = Project().Run(new PlaceSymbol(S(1), card), Catalog);
        Assert.Equal(Direction.Down, Assert.Single(Drawn(document, 1).PinAnchors).Outward);

        foreach (var (turn, way) in new[] { (Rotation.R90, Direction.Right), (Rotation.R180, Direction.Up), (Rotation.R270, Direction.Left) })
        {
            var turned = document.Run(new SetBox(S(1), Sym(1), [new("out1", ChannelBox.Turned(null, turn, mirror: false))]), Catalog);
            var pin = Assert.Single(Drawn(turned, 1).PinAnchors);
            Assert.Equal(way, pin.Outward);
            Assert.Equal((0, 0), (Math.Abs(pin.Position.X % 2.5), Math.Abs(pin.Position.Y % 2.5)));
        }

        Assert.Null(ChannelBox.Turned(BoxSide.Left, Rotation.R90, mirror: false));
        Assert.Equal(BoxSide.Left, ChannelBox.Turned(BoxSide.Right, Rotation.R0, mirror: true));
    }

    [Fact]
    public void ASignal_MovesNoPin()
    {
        var document = Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1")), Catalog);
        var function = document.Devices[D(Ecu)].Functions["in3"];
        var named = document.Run(new SetFunction(D(Ecu), "in3", function with { Signal = new string('W', 80), Load = D(Lamp) }), Catalog);

        Assert.Equal(Drawn(document, 1).PinAnchors, Drawn(named, 1).PinAnchors);
        Assert.StartsWith("E1", SymbolTextFields.Text(named, Catalog, TestParts.Ecu, named.Devices[D(Ecu)], named.Sheets[S(1)].Symbols[Sym(1)], TextField.Channel("in3", ChannelFact.Load)), StringComparison.Ordinal);
    }

    [Fact]
    public void ASymbolOfACompanysLibrary_IsKept()
    {
        var own = Symbol("acme/io-out", TestParts.HighSide, "Q");
        var catalog = new InMemoryPartCatalog([TestParts.Ecu], [own, InSymbol], functionTypes: TestParts.IoBlocks);
        var document = Empty(); // a project that uses dcad's symbol already goes on with it

        Assert.True(ChannelBox.IsCardOf(document, Catalog, TestParts.Ecu, "out1"));
        Assert.False(ChannelBox.IsCardOf(document, catalog, TestParts.Ecu, "out1"));
        Assert.True(ChannelBox.IsCardOf(document, catalog, TestParts.Ecu, "in3"));
    }

    [Fact]
    public void AFunction_IsDrawnOnce_AloneOrInOneBox()
    {
        var document = Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1")), Catalog);

        Assert.Equal(["in3", "out1"], SymbolResolver.PlacedRoles(document, Catalog, D(Ecu)).Order());
        FailsWith(document, new PlaceSymbol(S(1), Single(2, "in3")), "SYMBOL_FUNCTION_TWICE");
        FailsWith(document, new PlaceBox(S(2), Box(2, "in3")), "BOX_DRAWN_ELSEWHERE");
        FailsWith(document, new PlaceSymbol(S(1), Box(2, "out2", "out2")), "SYMBOL_FUNCTION_TWICE");
        FailsWith(document, new PlaceSymbol(S(1), Box(2, "nothing")), "SYMBOL_FUNCTION_MISSING");
        FailsWith(document, new PlaceSymbol(S(1), Box(2, "out2") with { Function = "can" }), "SYMBOL_BOX_MIXED");
        FailsWith(document, new PlaceSymbol(S(1), Box(2, "out2") with { Rotation = Rotation.R90 }), "SYMBOL_BOX_TURNED");
    }

    [Fact]
    public void ChannelsDrawnAloneOnThePage_MoveIntoTheBox_WithTheirWires()
    {
        var document = Wired(Project().Run(new PlaceSymbol(S(1), Single(2, "out1")), Catalog), 2, "1");
        var after = document.Run(new PlaceBox(S(1), Box(1, "out1", "in3")), Catalog);
        var sheet = after.Sheets[S(1)];

        Assert.Equal([Sym(1)], sheet.Symbols.Keys);
        Assert.Equal(new PinGraphicAnchor(Sym(1), new("X1", "1")), sheet.WireGraphics[Gr(1)].Start);
        Assert.Equal(WireRouting.Auto, sheet.WireGraphics[Gr(1)].Routing); // the pin is elsewhere now
        Assert.Equal(document.Wires, after.Wires);
        Assert.Equal(document.Devices, after.Devices);
    }

    [Fact]
    public void AChannelTakenOut_IsDrawnAlone_WithItsWire()
    {
        var document = Wired(Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1")), Catalog), 1, "1");
        FailsWith(document, new SetBox(S(1), Sym(1), [new("in3")]), "BOX_WIRED");

        var alone = document.Run(new SetBox(S(1), Sym(1), [new("in3")]) { TakenOut = [Single(2, "out1")] }, Catalog);
        Assert.Equal(new PinGraphicAnchor(Sym(2), new("X1", "1")), alone.Sheets[S(1)].WireGraphics[Gr(1)].Start);
        Assert.Equal(document.Wires, alone.Wires);

        var without = document.Run(new SetBox(S(1), Sym(1), [new("in3")]) { RemoveWires = true }, Catalog);
        Assert.Empty(without.Wires);
        Assert.Empty(without.Sheets[S(1)].WireGraphics);
    }

    [Fact]
    public void AWireShapedByHand_KeepsItsShape_WhileItsPinStays()
    {
        var document = Wired(Project().Run(new PlaceBox(S(1), Box(1, "out1", "in3")), Catalog), 1, "1");

        var same = document.Run(new SetBox(S(1), Sym(1), [new("out1"), new("in3"), new("out2")]), Catalog);
        Assert.Equal(WireRouting.Manual, same.Sheets[S(1)].WireGraphics[Gr(1)].Routing);

        var moved = document.Run(new SetBox(S(1), Sym(1), [new("out2"), new("out1"), new("in3")]), Catalog);
        Assert.Equal(WireRouting.Auto, moved.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
    }

    [Fact]
    public void AnEmptyOrLockedBox_IsRefused()
    {
        var document = Project().Run(new PlaceBox(S(1), Box(1, "in3")), Catalog);
        FailsWith(document, new SetBox(S(1), Sym(1), []), "BOX_EMPTY");
        FailsWith(document, new SetSymbolVariant(S(1), Sym(1), "out1"), "SYMBOL_IS_BOX");

        var locked = document.Run(new PlaceSymbol(S(1), Single(2, "out1") with { Ext = ValueDictionary<string, string>.Empty.SetItem(SymbolLock.Key, "true") }), Catalog);
        FailsWith(locked, new SetBox(S(1), Sym(1), [new("in3"), new("out1")]), "BOX_LOCKED");
    }

    [Fact]
    public void ABoxJoinsADeviceOfTheSamePart_WhoseChannelsAreFree()
    {
        var document = Wired(Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1")), Catalog), 1, "1")
            .Run(new AddDevice(NewDevice(3, "A2", TestParts.Ecu.Id)), Catalog);
        var pins = ValueDictionary<LocalPinRef, LocalPinRef>.Empty.SetItem(new("X1", "1"), new("X1", "1")).SetItem(new("X1", "3"), new("X1", "3"));

        var joined = document.Run(new JoinSymbolToDevice(S(1), Sym(1), D(3), null, pins), Catalog);

        Assert.Equal((D(3), 2), (joined.Sheets[S(1)].Symbols[Sym(1)].DeviceId, joined.Sheets[S(1)].Symbols[Sym(1)].Box.Count));
        Assert.Equal(D(3), joined.Wires[W(1)].A.Device);

        var taken = document.Run(new PlaceSymbol(S(2), Single(5, "in3") with { DeviceId = D(3) }), Catalog);
        FailsWith(taken, new JoinSymbolToDevice(S(1), Sym(1), D(3), null, pins), "JOIN_NO_FREE");
    }

    [Fact]
    public void APartChange_KeepsTheChannelsTheNewPartHas()
    {
        var smaller = TestParts.Ecu with { Id = PartId.Parse("acme/bcm-small"), Functions = [.. TestParts.Ecu.Functions.Where(f => f.Id != "out2")] };
        var catalog = new InMemoryPartCatalog([TestParts.Ecu, smaller, TestParts.Lamp], [OutSymbol, InSymbol], functionTypes: TestParts.IoBlocks);
        var document = Wired(Project().Run(new PlaceBox(S(1), Box(1, "in3", "out1", "out2")), Catalog), 1, "1");
        var pins = ValueDictionary.Create(TestParts.Ecu.ConnectionPoints[0].Pins.Select(p => new KeyValuePair<LocalPinRef, LocalPinRef>(new("X1", p.Id), new("X1", p.Id))));

        var changed = document.Run(new ChangeDevicePart(D(Ecu), smaller.Id, pins), catalog);
        Assert.Equal(["in3", "out1"], changed.Sheets[S(1)].Symbols[Sym(1)].Functions);

        var without = document.Run(new ChangeDevicePart(D(Ecu), smaller.Id, pins.Remove(new("X1", "3"))) { RemoveRoles = ["in3"] }, catalog);
        Assert.Equal(["out1"], without.Sheets[S(1)].Symbols[Sym(1)].Functions);
        Assert.Single(without.Sheets[S(1)].WireGraphics);
    }

    private static void FailsWith(ProjectDocument document, Commands.IDocumentCommand command, string code)
    {
        var result = command.Apply(document, new Commands.CommandContext(Catalog));
        Assert.False(result.Succeeded, $"Expected {code}, but the command succeeded.");
        Assert.Contains(code, result.Errors.Select(e => e.Code));
    }
}
