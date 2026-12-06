// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>CMD-CHGPART and CMD-SYMVAR: what refers to a pin follows it; a wire is never lost silently.</summary>
public sealed class ChangeDevicePartTests
{
    private static readonly LocalPinRef One = new("P", "1");
    private static readonly LocalPinRef Two = new("P", "2");
    private static readonly LocalPinRef Three = new("P", "3");
    private static readonly LocalPinRef A = new("Q", "a");
    private static readonly LocalPinRef B = new("Q", "b");

    // ADR 0020: a part's drawings are library symbols reached through its maps.
    private static readonly LibrarySymbol OldBody = new()
    {
        Id = SymbolRef.Parse("x/old-body"),
        Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(5, 0), Direction.Right)],
    };

    private static readonly LibrarySymbol NewBody = new()
    {
        Id = SymbolRef.Parse("x/new-body"),
        Pins = [new LibrarySymbolPin("a", new Point2(0, 0), Direction.Left)],
    };

    private static readonly Part Old = Make("x/old", "P", ["1", "2", "3"]) with
    {
        Functions = [new PartFunction { Id = "body", Type = FunctionTypes.BlackBox, Symbol = OldBody.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", One), new("2", Two)]) }],
    };

    private static readonly Part New = Make("x/new", "Q", ["a", "b"]) with
    {
        Functions = [new PartFunction { Id = "body", Type = FunctionTypes.BlackBox, Symbol = NewBody.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("a", A)]) }],
    };

    private static readonly Part Other = Make("x/other", "R", ["9"]);

    private static readonly CommandContext Parts = new(new InMemoryPartCatalog([Old, New, Other], [OldBody, NewBody]));

    private static readonly ValueDictionary<LocalPinRef, LocalPinRef> Keep =
        ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(One, A), new KeyValuePair<LocalPinRef, LocalPinRef>(Two, B)]);

    private static Part Make(string id, string port, string[] pins) => new()
    {
        Id = PartId.Parse(id),
        Manufacturer = "X",
        Mpn = id[2..],
        Group = ProductGroupId.Generic,
        ConnectionPoints = [new PortDef { Id = port, Kind = PortKind.Blade, Pins = ValueList.From(pins.Select(p => new PinDef { Id = p })) }],
    };

    private static ProjectDocument Apply(ProjectDocument document, IDocumentCommand command)
    {
        var result = command.Apply(document, Parts);
        Assert.True(result.Succeeded, result.ToString());
        return result.Document!;
    }

    /// <summary>D1 (old part) and D2 (other part) on a sheet, wired to pin 9 of D2 with one drawing.</summary>
    private static ProjectDocument Wired(LocalPinRef pin)
    {
        var document = Empty();
        document = Apply(document, new AddDevice(NewDevice(1, "K1", Old.Id)));
        document = Apply(document, new AddDevice(NewDevice(2, "K2", Other.Id)));
        document = Apply(document, new AddWire(NewWire(1, "1", new PinRef(D(1), pin.Port, pin.Pin), Pin(2, "R", "9"))));
        document = Apply(document, new AddSheet(NewSheet(1, 1)));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(0, 0) }));
        document = Apply(document, new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(50, 0) }));
        return Apply(document, new AddWireGraphic(S(1), new WireGraphic
        {
            Id = Gr(1),
            WireId = W(1),
            Start = new PinGraphicAnchor(Sym(1), pin),
            End = new PinGraphicAnchor(Sym(2), new LocalPinRef("R", "9")),
        }));
    }

    [Fact]
    public void Wires_DrawingsAndNotesFollowTheMap()
    {
        var before = Wired(One);
        before = before with
        {
            Devices = before.Devices.Update(D(1), d => d with
            {
                PinNotes = ValueDictionary.Create([new KeyValuePair<LocalPinRef, string>(One, "note"), new KeyValuePair<LocalPinRef, string>(Three, "gone")]),
            }),
        };

        var after = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep));

        Assert.Equal(New.Id, DeviceParts.MainId(after.Devices[D(1)]));
        Assert.Equal(new PinRef(D(1), "Q", "a"), after.Wires[W(1)].A);
        Assert.Equal(new PinGraphicAnchor(Sym(1), A), after.Sheets[S(1)].WireGraphics[Gr(1)].Start);
        Assert.Equal("note", Assert.Single(after.Devices[D(1)].PinNotes).Value);
        Assert.True(after.Devices[D(1)].HarnessConnectors.ContainsKey("Q"));
        Assert.False(after.Devices[D(1)].HarnessConnectors.ContainsKey("P"));
        Assert.Empty(DocumentValidator.Validate(after, Parts.Parts));
    }

    [Fact]
    public void AWireOnADroppedPin_RejectsTheChangeUntilConfirmed()
    {
        var before = Wired(Three);

        var rejected = new ChangeDevicePart(D(1), New.Id, Keep).Apply(before, Parts);
        Assert.False(rejected.Succeeded);
        Assert.Contains(rejected.Errors, e => e.Code == "CHANGE_PART_WIRES_ON_DROPPED_PINS");
        Assert.Equal([W(1)], ChangeDevicePart.WiresOnDroppedPins(before, D(1), Keep));

        var after = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep, RemoveWiresOnDroppedPins: true));
        Assert.Empty(after.Wires);
        Assert.Empty(after.Sheets[S(1)].WireGraphics);
    }

    [Theory]
    [InlineData("device", "DEVICE_NOT_FOUND")]
    [InlineData("part", "PART_NOT_FOUND")]
    [InlineData("twice", "CHANGE_PART_PIN_TWICE")]
    [InlineData("pin", "CHANGE_PART_PIN_MISSING")]
    public void BadInput_IsRejected(string kind, string code)
    {
        var map = kind switch
        {
            "twice" => ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(One, A), new KeyValuePair<LocalPinRef, LocalPinRef>(Two, A)]),
            "pin" => ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(One, new LocalPinRef("Q", "zz"))]),
            _ => Keep,
        };
        var command = new ChangeDevicePart(kind == "device" ? D(99) : D(1), kind == "part" ? PartId.Parse("x/none") : New.Id, map);

        var result = command.Apply(Wired(One), Parts);

        Assert.Contains(result.Errors, e => e.Code == code);
    }

    [Fact]
    public void ARoleThatCannotShowADrawnPin_FallsBackToTheGeneratedSymbol()
    {
        var before = Apply(Wired(Two), new SetSymbolVariant(S(1), Sym(1), "body"));

        var after = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep));

        Assert.Null(after.Sheets[S(1)].Symbols[Sym(1)].Function);
        Assert.Empty(DocumentValidator.Validate(after, Parts.Parts));
    }

    [Fact]
    public void ARoleTheNewPartShowsFully_Stays()
    {
        var before = Apply(Wired(One), new SetSymbolVariant(S(1), Sym(1), "body"));

        var after = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep));

        Assert.Equal("body", after.Sheets[S(1)].Symbols[Sym(1)].Function);
    }

    [Fact]
    public void BusMembersAndShieldsFollowOrGo()
    {
        var before = Wired(One) with
        {
            Networks = ValueDictionary.FromValues(
                [new BusNetwork { Id = Net(1), Name = "CAN", Members = [new BusMember(D(1), One, Three), new BusMember(D(1), Three, null)] }],
                n => n.Id),
            Cables = ValueDictionary.FromValues(
                [new Cable { Id = C(1), Tag = "W1", CablePartId = Other.Id, ShieldA = new PinRef(D(1), "P", "2"), ShieldB = new PinRef(D(1), "P", "3") }],
                c => c.Id),
        };

        var after = new ChangeDevicePart(D(1), New.Id, Keep).Apply(before, Parts).Document!;

        Assert.Equal(new BusMember(D(1), A, null), Assert.Single(after.Networks[Net(1)].Members));
        Assert.Equal(new PinRef(D(1), "Q", "b"), after.Cables[C(1)].ShieldA);
        Assert.Null(after.Cables[C(1)].ShieldB);
    }

    private static ProjectDocument WithConnector(ProjectDocument document, Func<HarnessConnector, HarnessConnector> update) =>
        document with
        {
            Devices = document.Devices.Update(D(1), d => d with { HarnessConnectors = d.HarnessConnectors.Update("P", update) }),
        };

    private static ValueDictionary<string, CavityAssignment> Cavities(params string[] pins) =>
        ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, CavityAssignment>(p, new CavityAssignment { CavityId = $"c{p}" })));

    [Fact]
    public void AMovedPort_TakesItsConnectorDataAndCavitiesAlong()
    {
        var before = WithConnector(Wired(One), c => c with
        {
            Tag = "X100",
            Cavities = Cavities("1", "3"),
            Ext = ValueDictionary.Create([new KeyValuePair<string, string>("plugin.x", "{}")]),
        });

        var connector = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep)).Devices[D(1)].HarnessConnectors["Q"];

        Assert.Equal("Q", connector.PortId);
        Assert.Equal("X100", connector.Tag);
        var cavity = Assert.Single(connector.Cavities);
        Assert.Equal("a", cavity.Key);
        Assert.Equal("c1", cavity.Value.CavityId);
        Assert.Single(connector.Ext);
    }

    [Fact]
    public void AKeptPort_RemapsItsCavitiesAndDropsThoseOfGonePins()
    {
        var shorter = Make("x/short", "P", ["1", "2"]);
        var swap = ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(One, Two), new KeyValuePair<LocalPinRef, LocalPinRef>(Two, One)]);
        var before = WithConnector(Wired(One), c => c with { Cavities = Cavities("1", "3") });
        var context = new CommandContext(new InMemoryPartCatalog([Old, New, Other, shorter]));

        var result = new ChangeDevicePart(D(1), shorter.Id, swap).Apply(before, context);

        Assert.True(result.Succeeded, result.ToString());
        var cavity = Assert.Single(result.Document!.Devices[D(1)].HarnessConnectors["P"].Cavities);
        Assert.Equal("2", cavity.Key);
        Assert.Equal("c1", cavity.Value.CavityId);
    }

    [Fact]
    public void ADynamicPart_GrowsToHoldThePinsMappedOntoIt()
    {
        var map = ValueDictionary.Create([new KeyValuePair<LocalPinRef, LocalPinRef>(One, new LocalPinRef("P", "2"))]);

        var after = Apply(Wired(One), new ChangeDevicePart(D(1), BuiltInParts.GenericDevice, map));

        Assert.Equal(2, after.Devices[D(1)].DynamicPinCount);
        Assert.Equal(new PinRef(D(1), "P", "2"), after.Wires[W(1)].A);
    }

    [Fact]
    public void ASubsetPinTheKeptRoleDoesNotDraw_LeavesTheSubset()
    {
        var before = Apply(Wired(One), new SetSymbolVariant(S(1), Sym(1), "body"));
        before = Apply(before, new SetSymbolPins(S(1), Sym(1), [One, Two]));

        var symbol = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep)).Sheets[S(1)].Symbols[Sym(1)];

        Assert.Equal("body", symbol.Function);
        Assert.Equal(A, Assert.Single(symbol.PinSubset));
    }

    [Fact]
    public void SetSymbolVariant_ToTheSameRoleKeepsThePinSubset()
    {
        var before = Apply(Wired(One), new SetSymbolVariant(S(1), Sym(1), "body"));
        before = Apply(before, new SetSymbolPins(S(1), Sym(1), [One]));

        var after = Apply(before, new SetSymbolVariant(S(1), Sym(1), "body"));

        Assert.Equal(One, Assert.Single(after.Sheets[S(1)].Symbols[Sym(1)].PinSubset));
    }

    [Fact]
    public void AConnectorWithPluginDataAndNoPlace_RejectsTheChange()
    {
        var before = Apply(Empty(), new AddDevice(NewDevice(1, "K1", Old.Id)));
        before = before with
        {
            Devices = before.Devices.Update(D(1), d => d with
            {
                HarnessConnectors = d.HarnessConnectors.Update("P", c => c with
                {
                    Ext = ValueDictionary.Create([new KeyValuePair<string, string>("acme.x", "1")]),
                }),
            }),
        };

        var rejected = new ChangeDevicePart(D(1), New.Id, ValueDictionary<LocalPinRef, LocalPinRef>.Empty).Apply(before, Parts);
        Assert.Contains(rejected.Errors, e => e.Code == "CHANGE_PART_CONNECTOR_DATA_LOST");

        var kept = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep));
        Assert.Equal("1", kept.Devices[D(1)].HarnessConnectors["Q"].Ext["acme.x"]);
    }

    [Fact]
    public void UpdateDevice_RefusesAPartChangeThatWouldDropAConnectorWithPluginData()
    {
        var before = Apply(Empty(), new AddDevice(NewDevice(1, "K1", Old.Id)));
        before = before with
        {
            Devices = before.Devices.Update(D(1), d => d with
            {
                HarnessConnectors = d.HarnessConnectors.Update("P", c => c with
                {
                    Ext = ValueDictionary.Create([new KeyValuePair<string, string>("acme.x", "1")]),
                }),
            }),
        };

        var rejected = new UpdateDevice(before.Devices[D(1)] with { Parts = DeviceParts.Only(New.Id) }).Apply(before, Parts);

        Assert.Contains(rejected.Errors, e => e.Code == "CHANGE_PART_CONNECTOR_DATA_LOST");
    }

    [Fact]
    public void SetSymbolVariant_ChangesTheRoleAndClearsThePinSubset()
    {
        var before = Apply(Wired(One), new SetSymbolPins(S(1), Sym(1), [One]));

        var after = Apply(before, new SetSymbolVariant(S(1), Sym(1), "body"));

        var symbol = after.Sheets[S(1)].Symbols[Sym(1)];
        Assert.Equal("body", symbol.Function);
        Assert.Empty(symbol.PinSubset);
    }

    [Fact]
    public void SetSymbolVariant_IsRejectedForAnUnknownRoleOrADrawnPinItLacks()
    {
        var unknown = new SetSymbolVariant(S(1), Sym(1), "nope").Apply(Wired(One), Parts);
        Assert.Contains(unknown.Errors, e => e.Code == "SYMBOL_FUNCTION_MISSING");

        var drawnOnThree = new SetSymbolVariant(S(1), Sym(1), "body").Apply(Wired(Three), Parts);
        Assert.False(drawnOnThree.Succeeded);
    }

    [Theory]
    [InlineData("sheet", "SHEET_NOT_FOUND")]
    [InlineData("symbol", "SYMBOL_NOT_FOUND")]
    public void SetSymbolVariant_NeedsItsSheetAndSymbol(string kind, string code)
    {
        var command = new SetSymbolVariant(kind == "sheet" ? S(9) : S(1), kind == "symbol" ? Sym(9) : Sym(1), null);

        Assert.Contains(command.Apply(Wired(One), Parts).Errors, e => e.Code == code);
    }

    [Theory]
    [InlineData("unknown role", "CHANGE_PART_ROLE_UNKNOWN")]
    [InlineData("other part", "CHANGE_PART_SPLIT_INVALID")]
    [InlineData("existing device", "CHANGE_PART_SPLIT_INVALID")]
    [InlineData("harness", "CHANGE_PART_SPLIT_HARNESS")]
    public void ASplit_IsRefused_WhenItCannotKeepEverything(string kind, string code)
    {
        // MD-10: a split moves a role to a new device of the old part; harness data on its pins is never moved silently.
        var before = Apply(Wired(One), new SetSymbolVariant(S(1), Sym(1), "body"));
        if (kind == "harness")
        {
            before = before with
            {
                Devices = before.Devices.Update(D(1), d => d with
                {
                    HarnessConnectors = ValueDictionary.Create([new KeyValuePair<string, HarnessConnector>("P", new HarnessConnector { PortId = "P", Tag = "K1", Cavities = ValueDictionary.Create([new KeyValuePair<string, CavityAssignment>("1", new CavityAssignment { CavityId = "1" })]) })]),
                }),
            };
        }

        var target = kind switch
        {
            "other part" => NewDevice(5, "K5", Other.Id),
            "existing device" => NewDevice(2, "K9", Old.Id),
            _ => NewDevice(5, "K5", Old.Id),
        };
        var role = kind == "unknown role" ? "nope" : "body";

        var result = new ChangeDevicePart(D(1), New.Id, Keep) { Split = ValueDictionary.Create([new KeyValuePair<string, Device>(role, target)]) }.Apply(before, Parts);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == code);
    }

    [Fact]
    public void RemoveRoles_DeletesThoseSymbolsAndTheirDrawings_InTheSameStep()
    {
        var before = Apply(Wired(One), new SetSymbolVariant(S(1), Sym(1), "body"));

        var after = Apply(before, new ChangeDevicePart(D(1), New.Id, Keep) { RemoveRoles = ["body"] });

        Assert.False(after.Sheets[S(1)].Symbols.ContainsKey(Sym(1)));
        Assert.Empty(after.Sheets[S(1)].WireGraphics);
        Assert.Equal(new PinRef(D(1), "Q", "a"), after.Wires[W(1)].A); // the wire stays, only its drawing went with the symbol
    }

    [Fact]
    public void RoleMap_RenamesTheRoleASymbolDraws()
    {
        var renamed = New with { Functions = [New.Functions[0] with { Id = "body-1" }] };
        var context = new CommandContext(new InMemoryPartCatalog([Old, renamed, Other], [OldBody, NewBody]));
        var before = Apply(Wired(One), new SetSymbolVariant(S(1), Sym(1), "body"));

        var result = new ChangeDevicePart(D(1), renamed.Id, Keep) { RoleMap = ValueDictionary.Create([new KeyValuePair<string, string>("body", "body-1")]) }.Apply(before, context);

        Assert.True(result.Succeeded, result.ToString());
        Assert.Equal("body-1", result.Document.Sheets[S(1)].Symbols[Sym(1)].Function);
    }
}
