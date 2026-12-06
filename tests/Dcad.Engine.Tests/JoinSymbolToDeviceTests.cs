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
using Dcad.Engine.Devices;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>MD-03, D-50: a symbol drawn first, on a provisional device, joins a real device's free piece.</summary>
public sealed class JoinSymbolToDeviceTests
{
    private static readonly LibrarySymbol NoContact = new()
    {
        Id = SymbolRef.Parse("test/no-contact"),
        Pins = [new LibrarySymbolPin("13", Point2.Origin, Direction.Up), new LibrarySymbolPin("14", new Point2(0, -10), Direction.Down)],
    };

    // What symbol-first placing makes for a changeover contact: a provisional device of one role.
    private static readonly Part LooseChangeover = TestParts.Relay with
    {
        Id = PartId.Parse("test/loose-changeover"),
        ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }, new PinDef { Id = "3" }] }],
        InternalLinks = [new(new("P", "1"), new("P", "2"), InternalLinkKind.ContactNO), new(new("P", "1"), new("P", "3"), InternalLinkKind.ContactNC)],
        Functions = [Map("contact", TestParts.RelayContact, ("30", "1"), ("87", "2"), ("87a", "3"))],
    };

    private static readonly Part LooseNo = TestParts.Relay with
    {
        Id = PartId.Parse("test/loose-no"),
        ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
        InternalLinks = [new(new("P", "1"), new("P", "2"), InternalLinkKind.ContactNO)],
        Functions = [Map("contact", NoContact, ("13", "1"), ("14", "2"))],
    };

    private static readonly InMemoryPartCatalog Catalog = new([.. TestParts.Catalog.Parts, LooseChangeover, LooseNo], [.. TestParts.Catalog.Symbols, NoContact]);

    private static readonly CommandContext Parts = new(Catalog);

    private static PartFunction Map(string role, LibrarySymbol symbol, params (string SymbolPin, string Pin)[] pins) => new()
    {
        Id = role,
        Type = FunctionTypes.BlackBox,
        Symbol = symbol.Id,
        Points = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.SymbolPin, new("P", p.Pin)))),
    };

    private static ProjectDocument Apply(ProjectDocument document, IDocumentCommand command)
    {
        var result = command.Apply(document, Parts);
        Assert.True(result.Succeeded, result.ToString());
        return result.Document;
    }

    /// <summary>K1 relay with its coil drawn; K4 a loose contact (Sym 4) wired on its pins 1 and 2 to lamp E1.</summary>
    private static ProjectDocument LooseContact(Part loose)
    {
        var document = Empty();
        document = Apply(document, new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)));
        document = Apply(document, new AddDevice(NewDevice(4, "K4", loose.Id)));
        document = Apply(document, new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)));
        document = Apply(document, new AddSheet(NewSheet(1, 1)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil", Position = new(50, 200) }));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(4), DeviceId = D(4), Function = "contact", Position = new(150, 200) }));
        document = Apply(document, new AddWire(NewWire(1, "1", Pin(4, "P", "1"), Pin(2, "X1", "1"))));
        document = Apply(document, new AddWire(NewWire(2, "2", Pin(4, "P", "2"), Pin(2, "X1", "2"))));
        return Apply(document, new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(4), new("P", "1")), End = new OffSheetAnchor(new(300, 200), Direction.Right) }));
    }

    [Fact]
    public void ALooseContact_JoinsTheRelaysFreeContact_WithItsWires_AndTheProvisionalDeviceGoes()
    {
        var document = LooseContact(LooseChangeover);

        var (role, map) = PartMatch.ForJoin(document, Catalog, S(1), Sym(4), D(1))!.Value;
        var after = Apply(document, new JoinSymbolToDevice(S(1), Sym(4), D(1), role, map));

        Assert.Equal("contact", role);
        Assert.Equal(Pin(1, "P", "30"), after.Wires[W(1)].A);
        Assert.Equal(Pin(1, "P", "87"), after.Wires[W(2)].A);
        Assert.Equal(new LocalPinRef("P", "30"), ((PinGraphicAnchor)after.Sheets[S(1)].WireGraphics[Gr(1)].Start).Pin);
        Assert.Equal((D(1), "contact"), (after.Sheets[S(1)].Symbols[Sym(4)].DeviceId, after.Sheets[S(1)].Symbols[Sym(4)].Function));
        Assert.False(after.Devices.ContainsKey(D(4)));
    }

    [Fact]
    public void ALooseNoContact_JoinsAChangeover_ByFunction()
    {
        var document = LooseContact(LooseNo);

        var (role, map) = PartMatch.ForJoin(document, Catalog, S(1), Sym(4), D(1))!.Value;

        Assert.Equal("contact", role);
        Assert.Equal(new LocalPinRef("P", "30"), map[new("P", "1")]);
        Assert.Equal(new LocalPinRef("P", "87"), map[new("P", "2")]);
    }

    [Fact]
    public void ADeviceWithNoFreePiece_OffersNothing_AndTheCommandRefuses()
    {
        var document = Apply(LooseContact(LooseChangeover), new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(9), DeviceId = D(1), Function = "contact", Position = new(250, 100) }));

        Assert.Null(PartMatch.ForJoin(document, Catalog, S(1), Sym(4), D(1)));
        var result = new JoinSymbolToDevice(S(1), Sym(4), D(1), "contact", ValueDictionary<LocalPinRef, LocalPinRef>.Empty).Apply(document, Parts);
        Assert.Contains(result.Errors, e => e.Code == "JOIN_NO_FREE");
    }

    [Theory]
    [InlineData("pin", "JOIN_PIN_MISSING")]
    [InlineData("same", "JOIN_SAME_DEVICE")]
    [InlineData("harness", "JOIN_HARNESS_DATA")]
    public void AJoinThatWouldLoseSomething_IsRefused(string kind, string code)
    {
        var document = LooseContact(LooseChangeover);
        var map = ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(new("P", "1"), new("P", "30")), new(new("P", "2"), new("P", "87"))]);
        if (kind == "harness")
        {
            document = document with
            {
                Devices = document.Devices.Update(D(4), d => d with
                {
                    HarnessConnectors = ValueDictionary.Create([new KeyValuePair<string, HarnessConnector>("P", new HarnessConnector { PortId = "P", Tag = "K4", Cavities = ValueDictionary.Create([new KeyValuePair<string, CavityAssignment>("1", new CavityAssignment { CavityId = "1" })]) })]),
                }),
            };
        }

        var command = kind switch
        {
            "pin" => new JoinSymbolToDevice(S(1), Sym(4), D(1), "contact", ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(new("P", "1"), new("P", "30"))])),
            "same" => new JoinSymbolToDevice(S(1), Sym(4), D(4), "contact", map),
            _ => new JoinSymbolToDevice(S(1), Sym(4), D(1), "contact", map),
        };

        var result = command.Apply(document, Parts);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == code);
    }

    [Fact]
    public void AnIoAssignmentThatFindsItsPinTaken_StaysOnTheSourcePin()
    {
        // K1's 30 already has an assignment; K4's on 1 cannot land there and must not be lost.
        static IoAssignment Io(string pin, string signal) => new() { Pin = new("P", pin), SignalName = signal, ConfiguredKind = IoKind.DigitalIn };
        var document = Apply(LooseContact(LooseChangeover), new AddSheet(NewSheet(2, 2)));
        document = Apply(document, new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(5), DeviceId = D(4), PinSubset = [new("P", "3")], Position = new(50, 50) }));
        document = document with
        {
            Devices = document.Devices
                .Update(D(1), d => d with { IoAssignments = ValueDictionary.Create([new KeyValuePair<LocalPinRef, IoAssignment>(new("P", "30"), Io("30", "K1-OWN"))]) })
                .Update(D(4), d => d with { IoAssignments = ValueDictionary.Create([new KeyValuePair<LocalPinRef, IoAssignment>(new("P", "1"), Io("1", "K4-MOVED"))]) }),
        };
        var (role, map) = PartMatch.ForJoin(document, Catalog, S(1), Sym(4), D(1))!.Value;

        var after = Apply(document, new JoinSymbolToDevice(S(1), Sym(4), D(1), role, map));

        Assert.Equal("K1-OWN", after.Devices[D(1)].IoAssignments[new("P", "30")].SignalName);
        Assert.Equal("K4-MOVED", after.Devices[D(4)].IoAssignments[new("P", "1")].SignalName);
    }

    [Fact]
    public void AProvisionalDeviceWithAnotherSymbol_Stays()
    {
        var document = Apply(LooseContact(LooseChangeover), new AddSheet(NewSheet(2, 2)));
        document = Apply(document, new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(5), DeviceId = D(4), PinSubset = [new("P", "3")], Position = new(50, 50) }));
        var (role, map) = PartMatch.ForJoin(document, Catalog, S(1), Sym(4), D(1))!.Value;

        var after = Apply(document, new JoinSymbolToDevice(S(1), Sym(4), D(1), role, map));

        Assert.True(after.Devices.ContainsKey(D(4)));
    }
}
