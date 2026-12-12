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

/// <summary>
/// ADR 0023 (same tag = same device), P6 c4: a symbol drawn first on a device with no part joins another device with no
/// part by taking its function along - a contact given the tag of a coil becomes that relay's contact (EPLAN: a function
/// belongs to the device its tag names).
/// </summary>
public sealed class JoinFunctionTests
{
    private static readonly FunctionDefinition Coil = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"] };

    private static readonly FunctionDefinition NoContact = new()
    {
        Id = FunctionTypeId.Parse("dcad/contact-no"),
        Points = ["13", "14"],
        Links = [new FunctionLink("13", "14", InternalLinkKind.ContactNO)],
    };

    private static readonly LibrarySymbol CoilSymbol = Symbol("dcad.iec/coil", Coil, "A1", "A2");

    private static readonly LibrarySymbol NoSymbol = Symbol("dcad.iec/contact-no", NoContact, "13", "14");

    private static readonly Part Relay = new()
    {
        Id = PartId.Parse("test/relay-coil"),
        Manufacturer = "Test",
        Mpn = "relay-coil",
        Group = ProductGroupId.Relay,
        ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "A1" }, new PinDef { Id = "A2" }] }],
        Functions = [new PartFunction { Id = "coil", Type = Coil.Id, Points = ValueDictionary.Create(new[] { "A1", "A2" }.Select(p => new KeyValuePair<string, LocalPinRef>(p, new("P", p)))) }],
    };

    private static readonly InMemoryPartCatalog Catalog = new([Relay], [CoilSymbol, NoSymbol], functionTypes: [Coil, NoContact]);

    private static LibrarySymbol Symbol(string id, FunctionDefinition block, params string[] pins) => new()
    {
        Id = SymbolRef.Parse(id),
        Function = block.Id,
        Pins = [.. pins.Select((p, i) => new LibrarySymbolPin(p, new Point2(10 * i, 0), Direction.Down))],
    };

    private static ProjectDocument Draw(ProjectDocument document, int device, int symbol, LibrarySymbol drawn)
    {
        var (id, function) = SymbolFirst.Function(document, Catalog, document.Devices[D(device)], drawn);
        return document.Run(new PlaceFunction(S(1), new SymbolInstance { Id = Sym(symbol), DeviceId = D(device), Function = id }, function), Catalog);
    }

    // K1: a coil drawn first; K2: a contact drawn first, wired on its pin 13 to E1.
    private static ProjectDocument CoilAndContact()
    {
        var document = Empty()
            .Run(new AddSheet(NewSheet(1, 1)), Catalog)
            .Run(new AddDevice(new Device { Id = D(1), Tag = "K1" }), Catalog)
            .Run(new AddDevice(new Device { Id = D(2), Tag = "K2" }), Catalog)
            .Run(new AddDevice(new Device { Id = D(3), Tag = "E1" }), Catalog);
        document = Draw(document, 1, 1, CoilSymbol);
        document = Draw(document, 2, 2, NoSymbol);
        document = Draw(document, 3, 3, CoilSymbol);
        return document.Run(new AddWire(NewWire(1, "1", Pin(2, "P", "13"), Pin(3, "P", "A1"))), Catalog);
    }

    [Fact]
    public void AContact_JoinsACoilWithNoPart_AsAFunctionOfThatDevice_WithItsWires()
    {
        var document = CoilAndContact().Run(new JoinFunctionToDevice(S(1), Sym(2), D(1)), Catalog);

        var k1 = document.Devices[D(1)];
        Assert.Equal(["coil", "contact-no"], k1.Functions.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(new LocalPinRef("P", "13"), k1.Functions["contact-no"].Points["13"]);
        Assert.Equal(new SymbolInstance { Id = Sym(2), DeviceId = D(1), Function = "contact-no" }, document.Sheets[S(1)].Symbols[Sym(2)]);
        Assert.Equal(Pin(1, "P", "13"), document.Wires[W(1)].A);
        Assert.False(document.Devices.ContainsKey(D(2)));
        Assert.Empty(DocumentValidator.Validate(document, Catalog));
    }

    [Fact]
    public void APinNameTheDeviceUses_GetsACounter()
    {
        var document = Draw(CoilAndContact(), 1, 4, NoSymbol);

        document = document.Run(new JoinFunctionToDevice(S(1), Sym(2), D(1)), Catalog);

        var joined = document.Devices[D(1)].Functions["contact-no2"];
        Assert.Equal(new LocalPinRef("P", "13.2"), joined.Points["13"]);
        Assert.Equal(Pin(1, "P", "13.2"), document.Wires[W(1)].A);
        Assert.Empty(DocumentValidator.Validate(document, Catalog));
    }

    [Fact]
    public void TheFunctionsOwnData_GoesAlong_AndWhatElseTheOldDeviceHas_Stays()
    {
        var document = Draw(CoilAndContact(), 2, 4, CoilSymbol);
        var contact = document.Devices[D(2)].Functions["contact-no"];
        document = document.Run(new SetFunction(D(2), "contact-no", contact with { Notes = "door" }), Catalog);

        document = document.Run(new JoinFunctionToDevice(S(1), Sym(2), D(1)), Catalog);

        Assert.Equal("door", document.Devices[D(1)].Functions["contact-no"].Notes);
        Assert.Equal(["coil"], document.Devices[D(2)].Functions.Keys);
        Assert.Empty(DocumentValidator.Validate(document, Catalog));
    }

    [Fact]
    public void ADeviceWithAPart_IsRefused()
    {
        var document = CoilAndContact();
        document = document with { Devices = document.Devices.SetItem(D(3), document.Devices[D(3)] with { Parts = DeviceParts.Only(Relay.Id), Functions = ValueDictionary<string, DeviceFunction>.Empty }) };

        var result = new JoinFunctionToDevice(S(1), Sym(2), D(3)).Apply(document, new CommandContext(Catalog));

        Assert.Contains(result.Errors, e => e.Code == "JOIN_HAS_PART");
    }
}
