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
        Function = TestParts.NormallyOpen.Id,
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
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "A",
                Pins =
                [
                    new PinDef { Id = "20", Role = PinRole.Power },
                    new PinDef { Id = "21" },
                    new PinDef { Id = "22" },
                ],
            },
        ],
        // The same channels under other ids and on other pins (ADR 0023 §8: a channel is a function).
        Functions =
        [
            TestParts.Channel("lo", TestParts.LowSide, "CH2", ["Q"], ["21"]) with { Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("A", "21"))]) },
            TestParts.Channel("hi", TestParts.HighSide, "CH1", ["Q"], ["22"]) with { Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("A", "22"))]) },
        ],
    };

    private static readonly InMemoryPartCatalog Catalog = new(
        [.. TestParts.Catalog.Parts, TwoChangeover, TwoNormallyOpen, EcuMoved],
        [.. TestParts.Catalog.Symbols, NoContact],
        functionTypes: TestParts.Catalog.FunctionTypes);

    private static readonly CommandContext Parts = new(Catalog);

    private static Part Relay(string id, string[] pins, InternalLink[] links, PartFunction[] maps) => TestParts.Relay with
    {
        Id = PartId.Parse(id),
        Mpn = id,
        ConnectionPoints = [new PortDef { Id = "P", Pins = [.. pins.Select(p => new PinDef { Id = p })] }],
        InternalLinks = [.. links],
        Functions = [.. maps],
    };

    private static InternalLink Link(string a, string b, InternalLinkKind kind) => new(new("P", a), new("P", b), kind);

    private static PartFunction Map(string role, LibrarySymbol symbol, params (string SymbolPin, string Pin)[] pins) => new()
    {
        Id = role,
        Type = symbol.Function ?? FunctionTypes.BlackBox,
        Symbol = symbol.Id,
        Points = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.SymbolPin, new("P", p.Pin)))),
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
            document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(i + 1), DeviceId = D(1), Function = roles[i], Position = new Point2(50 + (50 * i), 100) }));
        }

        return document;
    }

    private static LocalPinRef P(string pin) => new("P", pin);

    /// <summary>A device with no part (ADR 0023 §3) drawn as one PWM output on pin P.Q.</summary>
    private static ProjectDocument PartlessPwm()
    {
        var document = Apply(Apply(Empty(), new AddDevice(new Device { Id = D(1), Tag = "B1" })), new AddSheet(NewSheet(1, 1)));
        var output = new DeviceFunction
        {
            Type = TestParts.Pwm.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("P", "Q"))]),
        };
        return Apply(document, new PlaceFunction(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "pwm", Position = new Point2(50, 100) }, output));
    }

    [Fact]
    public void ADeviceWithNoPart_TakesAFunctionOfItsBlock_OrOneThatAllowsIt()
    {
        var match = PartMatch.Suggest(PartlessPwm(), Catalog, D(1), TestParts.Ecu);

        Assert.Empty(match.Unmatched);
        Assert.Equal("out1", match.RoleMap["pwm"]); // a high-side output that allows PWM
        Assert.Equal(new LocalPinRef("X1", "1"), match.PinMap[new LocalPinRef("P", "Q")]);
    }

    [Fact]
    public void ADeviceWithNoPart_FindsNoRoom_InFunctionsOfAnotherBlock()
    {
        var match = PartMatch.Suggest(PartlessPwm(), Catalog, D(1), EcuMoved); // plain high- and low-side outputs, no PWM

        Assert.Equal(["pwm"], match.Unmatched);
    }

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
    public void ADeletedRole_KeepsItsPinsOnTheDevice_AndPairsThemById()
    {
        // The new relay has the contact pins but draws only its coil: the user deletes the contact symbol.
        var coilOnly = Relay("test/relay-coil-only", ["85", "86", "30", "87"], [Link("85", "86", InternalLinkKind.Coil)], [Map("coil", TestParts.RelayCoil, ("85", "85"), ("86", "86"))]);
        var document = Placed(TestParts.Relay.Id, "coil", "contact");

        var split = PartMatch.Suggest(document, Catalog, D(1), coilOnly, new Dictionary<string, string?> { ["contact"] = null });
        var deleted = PartMatch.Suggest(document, Catalog, D(1), coilOnly, new Dictionary<string, string?> { ["contact"] = null }, new HashSet<string> { "contact" });

        Assert.Equal(["contact"], split.Unmatched);
        Assert.False(split.PinMap.ContainsKey(P("30")));
        Assert.Empty(deleted.Unmatched);
        Assert.Equal(P("30"), deleted.PinMap[P("30")]);
        Assert.Equal(P("87"), deleted.PinMap[P("87")]);
    }

    [Fact]
    public void JoinAndPartChange_PairAContactTheSameWay()
    {
        // K1 (one changeover) and K2 (two changeovers on other pin names): the contact goes to contact-1 either way.
        var document = Apply(Placed(TestParts.Relay.Id, "coil", "contact"), new AddDevice(NewDevice(2, "K2", TwoChangeover.Id)));

        var join = PartMatch.ForJoin(document, Catalog, S(1), Sym(2), D(2));
        var change = PartMatch.Suggest(document, Catalog, D(1), TwoChangeover);

        Assert.NotNull(join);
        Assert.Equal(change.RoleMap["contact"], join.Value.Role);
        Assert.Equal(change.PinMap[P("87")], join.Value.PinMap[P("87")]);
    }

    [Fact]
    public void ASplit_IsRefused_WhenAnotherSymbolHasAWireDrawnToTheRolesPin()
    {
        // K1 is drawn as coil + contact and once more as its generated box, with wire 1 drawn to 87 on the box.
        var document = Apply(Placed(TestParts.Relay.Id, "coil", "contact"), new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(9), DeviceId = D(1), Position = new Point2(300, 100) }));
        document = Apply(document, new Core.Commands.Wires.AddWire(NewWire(1, "1", Pin(1, "P", "87"), Pin(2, "X1", "1"))));
        document = Apply(document, new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(9), P("87")), End = new OffSheetAnchor(new(400, 100), Direction.Right) }));
        var match = PartMatch.Suggest(document, Catalog, D(1), TwoNormallyOpen);

        var result = new ChangeDevicePart(D(1), TwoNormallyOpen.Id, match.PinMap)
        {
            RoleMap = match.RoleMap,
            Split = ValueDictionary.Create([new KeyValuePair<string, Device>("contact", NewDevice(3, "K2", TestParts.Relay.Id))]),
        }.Apply(document, Parts);

        Assert.Contains(result.Errors, e => e.Code == "CHANGE_PART_SPLIT_DRAWN_ELSEWHERE");
    }

    [Fact]
    public void ThePiecesOfASnapshot_AreWorkedOutOnce()
    {
        var document = Placed(TestParts.Relay.Id, "coil", "contact");

        Assert.Same(FunctionPlacements.All(document, Catalog), FunctionPlacements.All(document, Catalog));
        Assert.NotSame(FunctionPlacements.All(document, Catalog), FunctionPlacements.All(document, TestParts.Catalog));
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
        Assert.Equal("contact", after.Sheets[S(1)].Symbols[Sym(2)].Function);
        Assert.Equal("coil", after.Sheets[S(1)].Symbols[Sym(1)].Function);
        Assert.Equal(TwoNormallyOpen.Id, DeviceParts.MainId(after.Devices[D(1)]));
    }
}
