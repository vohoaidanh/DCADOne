// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>
/// ADR 0023 §3, §4 (step P6 c4): a value is read in one order - a piece's from its device function, else its part
/// function; the whole item's from the device, else its part - and a device's value is its block's first number field.
/// </summary>
public sealed class DevicePropertiesTests
{
    private static readonly FunctionDefinition Fuse = new()
    {
        Id = FunctionTypeId.Parse("dcad/fuse"),
        Points = ["1", "2"],
        Links = [new FunctionLink("1", "2", InternalLinkKind.Fuse)],
        Properties = ["rating"],
    };

    private static readonly FunctionDefinition Coil = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"], Main = true, Properties = ["coilVoltage"] };

    private static readonly FunctionDefinition Contact = new() { Id = FunctionTypeId.Parse("dcad/contact-no"), Points = ["13", "14"], Properties = ["ratedCurrentNO"] };

    private static readonly FunctionDefinition Diode = new() { Id = FunctionTypeId.Parse("dcad/diode"), Points = ["A", "K"] };

    private static readonly LibrarySymbol FuseSymbol = new()
    {
        Id = SymbolRef.Parse("dcad.iec/fuse"),
        Function = Fuse.Id,
        Pins = [new LibrarySymbolPin("1", new(0, 0), Direction.Left), new LibrarySymbolPin("2", new(10, 0), Direction.Right)],
    };

    private static readonly Part FusePart = new()
    {
        Id = PartId.Parse("littel/ato-10"),
        Manufacturer = "Littelfuse",
        Mpn = "ato-10",
        Group = ProductGroupId.Generic,
        ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "a" }, new PinDef { Id = "b" }] }],
        Functions =
        [
            new PartFunction
            {
                Id = "fuse",
                Type = Fuse.Id,
                Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "a")), new("2", new("P", "b"))]),
                Values = ValueDictionary.Create([new KeyValuePair<string, string>("rating", "10")]),
            },
        ],
        Properties = ValueDictionary.Create([new KeyValuePair<string, string>("voltage", "32")]),
    };

    private static readonly InMemoryPartCatalog Catalog = new([FusePart], [FuseSymbol], attributeDefs: [new AttributeDef("ratedCurrentNO", AttributeKind.Number) { Quantity = Quantities.Current.Id }], functionTypes: [Fuse, Coil, Contact, Diode]);

    private static DeviceFunction Function(FunctionDefinition type, params (string Key, string Value)[] values) =>
        new()
        {
            Type = type.Id,
            Points = ValueDictionary.Create(type.Points.Select(p => new KeyValuePair<string, LocalPinRef>(p, new("P", p)))),
            Values = ValueDictionary.Create(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value))),
        };

    private static ProjectDocument WithPartless(params (string Id, DeviceFunction Function)[] functions)
    {
        var document = Empty().Run(new AddDevice(new Device { Id = D(1), Tag = "F1" }), Catalog);
        foreach (var (id, function) in functions)
        {
            document = document.Run(new AddFunction(D(1), id, function), Catalog);
        }

        return document;
    }

    private static ProjectDocument WithPart(params (string Key, string Value)[] own)
    {
        var document = Empty().Run(new AddDevice(new Device { Id = D(1), Tag = "F1", Parts = DeviceParts.Only(FusePart.Id) }), Catalog);
        var device = document.Devices[D(1)];
        return own.Length == 0
            ? document
            : document.Run(new SetFunction(D(1), "fuse", device.Functions["fuse"] with { Values = ValueDictionary.Create(own.Select(v => new KeyValuePair<string, string>(v.Key, v.Value))) }), Catalog);
    }

    [Fact]
    public void APiecesValue_IsItsDeviceFunctionsOwn_ElseItsPartFunctions()
    {
        var plain = WithPart();
        var measured = WithPart(("rating", "7.5"));

        Assert.Equal("10", DeviceProperties.Stored(plain, Catalog, plain.Devices[D(1)], "fuse", "rating"));
        Assert.Equal("7.5", DeviceProperties.Stored(measured, Catalog, measured.Devices[D(1)], "fuse", "rating"));
        Assert.Null(DeviceProperties.Stored(plain, Catalog, plain.Devices[D(1)], "fuse", "power"));
        Assert.Null(DeviceProperties.Stored(plain, Catalog, plain.Devices[D(1)], "nothing", "rating"));
    }

    [Fact]
    public void TheWholeItemsValue_IsTheDevicesOwn_ElseItsParts()
    {
        var document = WithPart();
        var device = document.Devices[D(1)];

        Assert.Equal("32", DeviceProperties.StoredOf(document, Catalog, device, "voltage"));
        Assert.Equal("58", DeviceProperties.StoredOf(document, Catalog, device with { Values = ValueDictionary.Create([new KeyValuePair<string, string>("voltage", "58")]) }, "voltage"));
        Assert.Null(DeviceProperties.StoredOf(document, Catalog, device, "capacity"));
    }

    [Fact]
    public void AValueField_IsTheBlocksFirstNumberField_AndABlockWithNoneHasNoValue()
    {
        var document = Empty();

        Assert.Equal("rating", DeviceProperties.ValueField(document, Catalog, Fuse.Id)?.Key);
        Assert.Equal(Quantities.Current.Id, DeviceProperties.ValueField(document, Catalog, Fuse.Id)?.Quantity);
        Assert.Equal("coilVoltage", DeviceProperties.ValueField(document, Catalog, Coil.Id)?.Key);
        Assert.Null(DeviceProperties.ValueField(document, Catalog, Diode.Id));
        Assert.Null(DeviceProperties.ValueField(document, Catalog, FunctionTypeId.Parse("dcad/unknown")));
    }

    [Fact]
    public void ADevicesValue_IsShownInItsUnit_FromTheMainFunctionFirst()
    {
        var relay = WithPartless(("contact", Function(Contact, ("ratedCurrentNO", "10"))), ("coil", Function(Coil, ("coilVoltage", "24"))));
        var fuse = WithPart();
        var diode = WithPartless(("d", Function(Diode)));

        Assert.Equal("24 V", DeviceProperties.Display(relay, Catalog, relay.Devices[D(1)]));
        Assert.Equal("10 A", DeviceProperties.Display(relay, Catalog, relay.Devices[D(1)], "contact"));
        Assert.Equal("10 A", DeviceProperties.Display(fuse, Catalog, fuse.Devices[D(1)]));
        Assert.Equal(string.Empty, DeviceProperties.Display(diode, Catalog, diode.Devices[D(1)]));
        Assert.Equal(("coil", "coilVoltage"), DeviceProperties.ValueOf(relay, Catalog, relay.Devices[D(1)]) is var (f, field) ? (f, field.Key) : default);
        Assert.Null(DeviceProperties.ValueOf(diode, Catalog, diode.Devices[D(1)]));
    }

    [Fact]
    public void AValueFieldWithNoLibraryDefinition_IsReadWithTheStandardOne()
    {
        var bare = new InMemoryPartCatalog([], [], functionTypes: [Fuse]);

        Assert.Equal(Quantities.Current.Id, DeviceProperties.ValueField(Empty(), bare, Fuse.Id)?.Quantity);
    }

    [Fact]
    public void ASymbolDrawnFirst_IsOneFunctionOfItsBlock_WithItsPinsAsTheDevicesPins()
    {
        var device = new Device { Id = D(1), Tag = "F1" };

        var (id, function) = SymbolFirst.Function(Empty(), Catalog, device, FuseSymbol);

        Assert.Equal("fuse", id);
        Assert.Equal(Fuse.Id, function.Type);
        Assert.Equal([new LocalPinRef("P", "1"), new LocalPinRef("P", "2")], function.Points.Values);
        Assert.Null(function.PartFunction);
    }

    [Fact]
    public void ASecondSymbolDrawnFirst_OnTheSameDevice_GetsPinsAndAnIdOfItsOwn()
    {
        var document = WithPartless(("fuse", Function(Fuse)));
        var device = document.Devices[D(1)];

        var (id, function) = SymbolFirst.Function(document, Catalog, device, FuseSymbol);
        var next = document.Run(new AddFunction(D(1), id, function), Catalog);

        Assert.Equal("fuse2", id);
        Assert.Equal([new LocalPinRef("P", "1.2"), new LocalPinRef("P", "2.2")], function.Points.Values);
        Assert.Equal(4, DevicePins.Of(next, Catalog, next.Devices[D(1)]).Count);
    }

    [Fact]
    public void AValueTyped_IsReadInItsQuantity_AndATextThatIsNoneIsRefused()
    {
        var field = DeviceProperties.ValueField(Empty(), Catalog, Fuse.Id)!;

        Assert.True(DeviceProperties.TryRead(field, "7,5 A", out var value, out _));
        Assert.Equal("7.5", value);
        Assert.True(DeviceProperties.TryRead(field, " ", out var none, out _));
        Assert.Equal(string.Empty, none);
        Assert.False(DeviceProperties.TryRead(field, "big", out _, out var error));
        Assert.Contains("big", error, StringComparison.Ordinal);
    }

    [Fact]
    public void APartsValue_IsItsValueFunctionsValue_AndEmptyWithoutOne()
    {
        Assert.Equal("10 A", DeviceProperties.Display(Catalog, FusePart));
        Assert.Equal(string.Empty, DeviceProperties.Display(Catalog, FusePart with { Functions = [FusePart.Functions[0] with { Values = ValueDictionary<string, string>.Empty }] }));
        Assert.Equal(string.Empty, DeviceProperties.Display(InMemoryPartCatalog.Empty, FusePart));
    }

    [Fact]
    public void WithValue_SetsOrClearsAFunctionsOwnValue()
    {
        // P8: New device writes the value it was given through DeviceProperties, as it reads it.
        var function = new DeviceFunction { Type = Fuse.Id };

        var rated = DeviceProperties.WithValue(function, "rating", "20");

        Assert.Equal("20", rated.Values["rating"]);
        Assert.False(DeviceProperties.WithValue(rated, "rating", string.Empty).Values.ContainsKey("rating"));
    }

    [Fact]
    public void Quantities_GivesEveryPartOfADevice_WithItsQuantity()
    {
        // P7: the BOM counts every part a device is made of (a relay and two fuses on it).
        var device = new Device { Id = D(1), Tag = "K1", Parts = [new DevicePart(FusePart.Id), new DevicePart(PartId.Parse("test/socket"), 2)] };

        Assert.Equal([(FusePart.Id, 1), (PartId.Parse("test/socket"), 2)], DeviceParts.Quantities(device).Select(p => (p.PartId, p.Quantity)));
    }

    [Fact]
    public void ListText_NamesEveryPart_WithAQuantityAboveOne()
    {
        var device = new Device { Id = D(1), Tag = "K1", Parts = [new DevicePart(FusePart.Id), new DevicePart(PartId.Parse("test/socket"), 2)] };

        Assert.Equal($"{FusePart.Id}, test/socket × 2", DeviceParts.ListText(device));
        Assert.Equal(string.Empty, DeviceParts.ListText(new Device { Id = D(2), Tag = "F1" }));
    }
}

