// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using Dcad.Engine.Devices;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>ADR 0021: a library symbol bound to channels of a device by the placed symbol's own pin map.</summary>
public sealed class BoundSymbolTests
{
    // An output point: one pin that takes a high-side output; a stub bound to it.
    private static readonly LibrarySymbol Output = new()
    {
        Id = SymbolRef.Parse("test/io-out"),
        Graphics = [new RectanglePrimitive(new Point2(-7.5, -2.5), Point2.Origin), new LinePrimitive(Point2.Origin, new Point2(2.5, 0)) { Pin = "Q" }],
        Pins = [new LibrarySymbolPin("Q", new Point2(2.5, 0), Direction.Right, IoKind: IoKind.HighSideOut)],
    };

    // A block of two outputs, the second optional.
    private static readonly LibrarySymbol Block = new()
    {
        Id = SymbolRef.Parse("test/io-block"),
        Pins =
        [
            new LibrarySymbolPin("Q0", Point2.Origin, Direction.Down, IoKind: IoKind.HighSideOut),
            new LibrarySymbolPin("Q1", new Point2(5, 0), Direction.Down, Optional: true, IoKind: IoKind.HighSideOut),
        ],
    };

    private static readonly InMemoryPartCatalog Catalog = new(TestParts.Catalog.Parts, [.. TestParts.Catalog.Symbols, Output, Block]);

    private static readonly CommandContext Parts = new(Catalog);

    private static LocalPinRef X1(string pin) => new("X1", pin);

    private static ValueDictionary<string, LocalPinRef> Bind(params (string SymbolPin, string Pin)[] pins) =>
        ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.SymbolPin, X1(p.Pin))));

    private static ProjectDocument Apply(ProjectDocument document, IDocumentCommand command)
    {
        var result = command.Apply(document, Parts);
        Assert.True(result.Succeeded, result.ToString());
        return result.Document;
    }

    /// <summary>A1 (the test ECU) with output point Sym 1 bound to X1:1 and wired to lamp E1.</summary>
    private static ProjectDocument PointOnA1()
    {
        var document = Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        document = Apply(document, new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)));
        document = Apply(document, new AddSheet(NewSheet(1, 1)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Library = Output.Id, Binding = Bind(("Q", "1")), Position = new(100, 100) }));
        return Apply(document, new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))));
    }

    [Fact]
    public void ABoundSymbol_IsDrawnWithItsOwnBinding_AndShowsOnlyThosePins()
    {
        var document = PointOnA1();
        var symbol = document.Sheets[S(1)].Symbols[Sym(1)];

        var drawing = SymbolResolver.ForInstance(document, Catalog, TestParts.Ecu, symbol)!;

        Assert.Equal([X1("1")], drawing.PinAnchors.Select(a => a.Pin));
        Assert.Equal([X1("1")], SymbolResolver.ShownPins(document, Catalog, TestParts.Ecu, document.Devices[D(1)], symbol));
        Assert.Contains(Output.Id, document.LocalSymbols.Keys); // embedded like a mapped symbol
        var piece = DeviceFunctions.Of(document, Catalog, D(1)).Single(p => p.Pin == X1("1"));
        Assert.Equal(Sym(1), Assert.Single(piece.Placements).Symbol);
    }

    [Fact]
    public void AnOptionalPinOfABlock_MayStayUnbound()
    {
        var document = Apply(Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id))), new AddSheet(NewSheet(1, 1)));

        var after = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Library = Block.Id, Binding = Bind(("Q0", "1")), Position = new(100, 100) }));

        Assert.Single(SymbolResolver.ForInstance(after, Catalog, TestParts.Ecu, after.Sheets[S(1)].Symbols[Sym(1)])!.PinAnchors);
    }

    [Theory]
    [InlineData("mixed", "SYMBOL_INSTANCE_MIXED")]
    [InlineData("unknown symbol", "SYMBOL_INSTANCE_SYMBOL_MISSING")]
    [InlineData("unbound", "SYMBOL_INSTANCE_MAP_INCOMPLETE")]
    [InlineData("no such symbol pin", "SYMBOL_INSTANCE_MAP_INCOMPLETE")]
    [InlineData("no such device pin", "SYMBOL_INSTANCE_PIN_MISSING")]
    [InlineData("twice", "SYMBOL_INSTANCE_PIN_TWICE")]
    public void TheValidator_ChecksABoundSymbol(string kind, string code)
    {
        var good = new SymbolInstance { Id = Sym(1), DeviceId = D(1), Library = Block.Id, Binding = Bind(("Q0", "1")), Position = new(100, 100) };
        var symbol = kind switch
        {
            "mixed" => good with { SymbolId = "body" },
            "unknown symbol" => good with { Library = SymbolRef.Parse("test/none") },
            "unbound" => good with { Binding = Bind(("Q1", "1")) },
            "no such symbol pin" => good with { Binding = Bind(("Q0", "1"), ("Z", "2")) },
            "no such device pin" => good with { Binding = Bind(("Q0", "99")) },
            _ => good with { Binding = Bind(("Q0", "1"), ("Q1", "1")) },
        };
        var document = Apply(Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id))), new AddSheet(NewSheet(1, 1)));
        document = document with { Sheets = document.Sheets.Update(S(1), s => s with { Symbols = s.Symbols.Add(Sym(1), symbol) }) };

        Assert.Contains(DocumentValidator.Validate(document, Catalog), e => e.Code == code);
    }

    [Fact]
    public void Rebinding_MovesTheWire_BySymbolPin()
    {
        var document = PointOnA1();

        var after = Apply(document, new BindSymbolPins(S(1), Sym(1), D(1), Output.Id, Bind(("Q", "2"))));

        Assert.Equal(Pin(1, "X1", "2"), after.Wires[W(1)].A);
        Assert.Equal(X1("2"), after.Sheets[S(1)].Symbols[Sym(1)].Binding["Q"]);
    }

    [Fact]
    public void BindingAProvisionalPointToTheEcu_IsAJoin_AndTheProvisionalDeviceGoes()
    {
        // MD-14, D-62: an output drawn with no device chosen sits on a provisional one-pin device, then is bound to A1.
        var point = TestParts.Lamp with
        {
            Id = PartId.Parse("test/io-point-out"),
            ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "Q", Io = new IoChannel { Kind = IoKind.HighSideOut } }] }],
            InternalLinks = [],
            Functions = [new PartFunction { Id = "symbol", Type = FunctionTypes.BlackBox, Symbol = Output.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("P", "Q"))]) }],
        };
        var catalog = new InMemoryPartCatalog([.. Catalog.Parts, point], Catalog.Symbols);
        var context = new CommandContext(catalog);
        ProjectDocument Run(ProjectDocument d, IDocumentCommand c)
        {
            var r = c.Apply(d, context);
            Assert.True(r.Succeeded, r.ToString());
            return r.Document;
        }

        var document = Run(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        document = Run(document, new AddDevice(NewDevice(3, "A3", point.Id)));
        document = Run(document, new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)));
        document = Run(document, new AddSheet(NewSheet(1, 1)));
        document = Run(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(3), SymbolId = "symbol", Position = new(100, 100) }));
        document = Run(document, new AddWire(NewWire(1, "1", Pin(3, "P", "Q"), Pin(2, "X1", "1"))));

        var after = Run(document, new BindSymbolPins(S(1), Sym(1), D(1), Output.Id, Bind(("Q", "1"))));

        Assert.Equal(Pin(1, "X1", "1"), after.Wires[W(1)].A);
        Assert.False(after.Devices.ContainsKey(D(3)));
        var bound = after.Sheets[S(1)].Symbols[Sym(1)];
        Assert.Equal((D(1), Output.Id, (string?)null), (bound.DeviceId, bound.Library, bound.SymbolId));
    }

    [Fact]
    public void APartChange_KeepsABinding_OrLeavesTheRemainingPinsGenerated()
    {
        var document = PointOnA1();
        var keep = ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(X1("1"), X1("2")), new(X1("2"), X1("1"))]);

        var swapped = Apply(document, new ChangeDevicePart(D(1), TestParts.Ecu.Id, keep));
        Assert.Equal(X1("2"), swapped.Sheets[S(1)].Symbols[Sym(1)].Binding["Q"]);

        var lost = new ChangeDevicePart(D(1), TestParts.Ecu.Id, ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(X1("2"), X1("2"))]), RemoveWiresOnDroppedPins: true).Apply(document, Parts);
        Assert.True(lost.Succeeded, lost.ToString());
        var loosened = lost.Document.Sheets[S(1)].Symbols[Sym(1)];
        Assert.Null(loosened.Library);
        Assert.Empty(loosened.Binding);
    }

    [Fact]
    public void ABoundSymbol_HasNoVariants() =>
        Assert.Contains(new SetSymbolVariant(S(1), Sym(1), "body").Apply(PointOnA1(), Parts).Errors, e => e.Code == "SYMBOL_VARIANT_BOUND");

    [Fact]
    public void Rebinding_LeavesTheIoListAndNotes_OnTheirHardwarePins()
    {
        // Review fix: an I/O assignment and a note describe the channel, not the drawing; a rebind moves only wires.
        var document = PointOnA1();
        var horn = new IoAssignment { Pin = X1("1"), SignalName = "Horn", ConfiguredKind = IoKind.HighSideOut };
        var door = new IoAssignment { Pin = X1("2"), SignalName = "Door", ConfiguredKind = IoKind.LowSideOut };
        document = document with
        {
            Devices = document.Devices.Update(D(1), d => d with
            {
                IoAssignments = ValueDictionary.Create([new KeyValuePair<LocalPinRef, IoAssignment>(X1("1"), horn), new(X1("2"), door)]),
                PinNotes = ValueDictionary.Create([new KeyValuePair<LocalPinRef, string>(X1("1"), "fused 10 A")]),
            }),
        };

        var after = Apply(document, new BindSymbolPins(S(1), Sym(1), D(1), Output.Id, Bind(("Q", "2"))));

        Assert.Equal(Pin(1, "X1", "2"), after.Wires[W(1)].A);
        Assert.Equal("Horn", after.Devices[D(1)].IoAssignments[X1("1")].SignalName);
        Assert.Equal("Door", after.Devices[D(1)].IoAssignments[X1("2")].SignalName);
        Assert.Equal("fused 10 A", after.Devices[D(1)].PinNotes[X1("1")]);
    }

    [Fact]
    public void Joining_KeepsTheTargetsOwnNoteAndIoRow_AndAddsTheMovedNote()
    {
        var document = Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        document = Apply(document, new AddDevice(NewDevice(3, "A3", TestParts.Ecu.Id)));
        document = Apply(document, new AddSheet(NewSheet(1, 1)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(3), Library = Output.Id, Binding = Bind(("Q", "1")), Position = new(100, 100) }));
        document = document with
        {
            Devices = document.Devices
                .Update(D(1), d => d with
                {
                    PinNotes = ValueDictionary.Create([new KeyValuePair<LocalPinRef, string>(X1("1"), "target note")]),
                    IoAssignments = ValueDictionary.Create([new KeyValuePair<LocalPinRef, IoAssignment>(X1("1"), new IoAssignment { Pin = X1("1"), SignalName = "Mine", ConfiguredKind = IoKind.HighSideOut })]),
                })
                .Update(D(3), d => d with
                {
                    PinNotes = ValueDictionary.Create([new KeyValuePair<LocalPinRef, string>(X1("1"), "moved note")]),
                    IoAssignments = ValueDictionary.Create([new KeyValuePair<LocalPinRef, IoAssignment>(X1("1"), new IoAssignment { Pin = X1("1"), SignalName = "Theirs", ConfiguredKind = IoKind.HighSideOut })]),
                }),
        };

        var after = Apply(document, new BindSymbolPins(S(1), Sym(1), D(1), Output.Id, Bind(("Q", "1"))));

        Assert.Equal("target note; moved note", after.Devices[D(1)].PinNotes[X1("1")]);
        Assert.Equal("Mine", after.Devices[D(1)].IoAssignments[X1("1")].SignalName);
    }

    [Fact]
    public void ABusMemberWhosePinsWouldEndOnTwoDevices_RefusesTheMove()
    {
        var document = Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        document = Apply(document, new AddDevice(NewDevice(3, "A3", TestParts.Ecu.Id)));
        document = Apply(document, new AddSheet(NewSheet(1, 1)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(3), Library = Output.Id, Binding = Bind(("Q", "3")), Position = new(100, 100) }));
        document = document with
        {
            Networks = ValueDictionary.FromValues([new BusNetwork { Id = Nw(1), Name = "CAN", Kind = BusKind.Can, Members = [new BusMember(D(3), X1("3"), X1("4"))] }], n => n.Id),
        };

        var result = new BindSymbolPins(S(1), Sym(1), D(1), Output.Id, Bind(("Q", "3"))).Apply(document, Parts);

        Assert.Contains(result.Errors, e => e.Code == "BIND_BUS_MEMBER_SPLIT");
    }

    [Fact]
    public void AGeneratedSymbol_JoinsTheTargetsFreePinsWithTheSameIds()
    {
        // MD-03: a connector's or ECU's pins drawn on a provisional device join the real one pin for pin.
        var document = Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        document = Apply(document, new AddDevice(NewDevice(3, "A3", TestParts.Ecu.Id)));
        document = Apply(document, new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)));
        document = Apply(document, new AddSheet(NewSheet(1, 1)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(3), PinSubset = [X1("5"), X1("6")], Position = new(100, 100) }));
        document = Apply(document, new AddWire(NewWire(1, "1", Pin(3, "X1", "5"), Pin(2, "X1", "1"))));

        var (role, map) = PartMatch.ForJoin(document, Catalog, S(1), Sym(1), D(1))!.Value;
        var after = Apply(document, new JoinSymbolToDevice(S(1), Sym(1), D(1), role, map));

        Assert.Null(role);
        Assert.Equal(Pin(1, "X1", "5"), after.Wires[W(1)].A);
        Assert.Equal([X1("5"), X1("6")], after.Sheets[S(1)].Symbols[Sym(1)].PinSubset);
        Assert.False(after.Devices.ContainsKey(D(3)));
    }

    [Fact]
    public void BoundSymbols_CarryNoCrossReferenceLists()
    {
        // A controller drawn as I/O points: no point lists the others (they are known by their channels).
        var document = PointOnA1();
        document = Apply(document, new AddSheet(NewSheet(2, 2)));
        document = Apply(document, new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Library = Output.Id, Binding = Bind(("Q", "2")), Position = new(100, 100) }));

        var references = CrossReferences.CrossReferenceBuilder.Build(document, Catalog);

        Assert.DoesNotContain(references.DeviceReferences, r => r.Device == D(1));
    }
}
