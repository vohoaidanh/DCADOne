// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>MD-10: a part change matched by function: roles by kind, pins through symbol pins or by channel.</summary>
public sealed class PartMatchTests
{
    private static readonly LibrarySymbol NoContact = new()
    {
        Id = SymbolRef.Parse("test/no-contact"),
        Pins = [new LibrarySymbolPin("13", Point2.Origin, Direction.Up), new LibrarySymbolPin("14", new Point2(0, -10), Direction.Down)],
    };

    // A relay with two changeovers on other pin names, drawn by the same coil and contact symbols as TestParts.Relay.
    private static readonly Part TwoChangeover = Relay("test/relay-2co", ["A1", "A2", "C1", "N1", "F1", "C2", "N2", "F2"],
        [Link("A1", "A2", InternalLinkKind.Coil), Link("C1", "N1", InternalLinkKind.ContactNO), Link("C1", "F1", InternalLinkKind.ContactNC), Link("C2", "N2", InternalLinkKind.ContactNO), Link("C2", "F2", InternalLinkKind.ContactNC)],
        [Map("coil", TestParts.RelayCoil, ("85", "A1"), ("86", "A2")), Map("contact-1", TestParts.RelayContact, ("30", "C1"), ("87", "N1"), ("87a", "F1")), Map("contact-2", TestParts.RelayContact, ("30", "C2"), ("87", "N2"), ("87a", "F2"))]);

    // Only NO contacts, drawn by another symbol.
    private static readonly Part TwoNormallyOpen = Relay("test/relay-2no", ["85", "86", "3", "4", "5", "6"],
        [Link("85", "86", InternalLinkKind.Coil), Link("3", "4", InternalLinkKind.ContactNO), Link("5", "6", InternalLinkKind.ContactNO)],
        [Map("coil", TestParts.RelayCoil, ("85", "85"), ("86", "86")), Map("contact-1", NoContact, ("13", "3"), ("14", "4")), Map("contact-2", NoContact, ("13", "5"), ("14", "6"))]);

    private static readonly Part EcuMoved = TestParts.Ecu with
    {
        Id = PartId.Parse("test/ecu-2"),
        Ports =
        [
            new PortDef
            {
                Id = "A",
                Pins =
                [
                    new PinDef { Id = "20", Function = PinFunction.Power },
                    new PinDef { Id = "21", Io = new IoChannel { Kind = IoKind.LowSideOut, ChannelName = "CH2" } },
                    new PinDef { Id = "22", Io = new IoChannel { Kind = IoKind.HighSideOut, ChannelName = "CH1" } },
                ],
            },
        ],
    };

    private static readonly InMemoryPartCatalog Catalog = new(
        [.. TestParts.Catalog.Parts, TwoChangeover, TwoNormallyOpen, EcuMoved],
        [.. TestParts.Catalog.Symbols, NoContact]);

    private static readonly CommandContext Parts = new(Catalog);

    private static Part Relay(string id, string[] pins, InternalLink[] links, SymbolMap[] maps) => TestParts.Relay with
    {
        Id = PartId.Parse(id),
        Mpn = id,
        Ports = [new PortDef { Id = "P", Pins = [.. pins.Select(p => new PinDef { Id = p })] }],
        InternalLinks = [.. links],
        SymbolMaps = [.. maps],
    };

    private static InternalLink Link(string a, string b, InternalLinkKind kind) => new(new("P", a), new("P", b), kind);

    private static SymbolMap Map(string role, LibrarySymbol symbol, params (string SymbolPin, string Pin)[] pins) => new()
    {
        Role = role,
        Symbol = symbol.Id,
        PinMap = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.SymbolPin, new("P", p.Pin)))),
    };

    private static ProjectDocument Apply(ProjectDocument document, IDocumentCommand command)
    {
        var result = command.Apply(document, Parts);
        Assert.True(result.Succeeded, result.ToString());
        return result.Document;
    }

    private static ProjectDocument Placed(PartId part, params string[] roles)
    {
        var document = Apply(Apply(Empty(), new AddDevice(NewDevice(1, "K1", part))), new AddSheet(NewSheet(1, 1)));
        for (var i = 0; i < roles.Length; i++)
        {
            document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(i + 1), DeviceId = D(1), SymbolId = roles[i], Position = new Point2(50 + (50 * i), 100) }));
        }

        return document;
    }

    private static LocalPinRef P(string pin) => new("P", pin);

    [Fact]
    public void AChangeoverOntoATwoChangeoverRelay_PairsThroughTheSymbolPins()
    {
        var document = Placed(TestParts.Relay.Id, "coil", "contact");

        var match = PartMatch.Suggest(document, Catalog, D(1), TwoChangeover);

        Assert.Equal("coil", match.RoleMap["coil"]);
        Assert.Equal("contact-1", match.RoleMap["contact"]);
        Assert.Empty(match.Unmatched);
        Assert.Equal(P("C1"), match.PinMap[P("30")]);
        Assert.Equal(P("N1"), match.PinMap[P("87")]);
        Assert.Equal(P("F1"), match.PinMap[P("87a")]);
        Assert.Equal(P("A1"), match.PinMap[P("85")]);
    }

    [Fact]
    public void AChangeoverOntoNoOnlyContacts_HasNoRoom_AndIsSplit()
    {
        var document = Placed(TestParts.Relay.Id, "coil", "contact");

        var match = PartMatch.Suggest(document, Catalog, D(1), TwoNormallyOpen);

        Assert.Equal(["contact"], match.Unmatched);
        Assert.False(match.RoleMap.ContainsKey("contact"));
        Assert.False(match.PinMap.ContainsKey(P("30"))); // leaves with the split, not mapped
    }

    [Fact]
    public void NoContactsOntoChangeovers_PairByFunction_CommonAndNormallyOpen()
    {
        var document = Placed(TwoNormallyOpen.Id, "coil", "contact-1", "contact-2");

        var match = PartMatch.Suggest(document, Catalog, D(1), TwoChangeover);

        Assert.Equal("contact-1", match.RoleMap["contact-1"]);
        Assert.Equal("contact-2", match.RoleMap["contact-2"]);
        Assert.Equal(P("C1"), match.PinMap[P("3")]);
        Assert.Equal(P("N1"), match.PinMap[P("4")]);
        Assert.Equal(P("N2"), match.PinMap[P("6")]);
    }

    [Fact]
    public void AnEcu_PairsByChannelName_NotByPosition()
    {
        var document = Apply(Empty(), new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));

        var match = PartMatch.Suggest(document, Catalog, D(1), EcuMoved);

        Assert.Equal(new LocalPinRef("A", "22"), match.PinMap[new("X1", "1")]);
        Assert.Equal(new LocalPinRef("A", "21"), match.PinMap[new("X1", "2")]);
    }

    [Fact]
    public void TheSuggestion_AppliedWithASplit_KeepsEveryWire()
    {
        var document = Apply(Placed(TestParts.Relay.Id, "coil", "contact"), new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)));
        document = Apply(document, new Core.Commands.Wires.AddWire(NewWire(1, "1", Pin(1, "P", "87"), Pin(2, "X1", "1"))));
        var match = PartMatch.Suggest(document, Catalog, D(1), TwoNormallyOpen);
        var k2 = NewDevice(3, "K2", TestParts.Relay.Id);

        var after = Apply(document, new ChangeDevicePart(D(1), TwoNormallyOpen.Id, match.PinMap)
        {
            RoleMap = match.RoleMap,
            Split = ValueDictionary.Create([new KeyValuePair<string, Device>("contact", k2)]),
        });

        Assert.Equal(Pin(3, "P", "87"), after.Wires[W(1)].A);
        Assert.Equal(D(3), after.Sheets[S(1)].Symbols[Sym(2)].DeviceId);
        Assert.Equal("contact", after.Sheets[S(1)].Symbols[Sym(2)].SymbolId);
        Assert.Equal("coil", after.Sheets[S(1)].Symbols[Sym(1)].SymbolId);
        Assert.Equal(TwoNormallyOpen.Id, after.Devices[D(1)].PartId);
    }
}
