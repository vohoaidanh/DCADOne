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
/// ADR 0023 §3 (step P6 c): a device with no part has the pins of its functions, the links of their blocks and its own
/// values; functions are added, set, removed and placed by command.
/// </summary>
public sealed class PartlessDeviceTests
{
    private static readonly FunctionDefinition Fuse = new()
    {
        Id = FunctionTypeId.Parse("dcad/fuse"),
        Points = ["1", "2"],
        Links = [new FunctionLink("1", "2", InternalLinkKind.Fuse)],
        Properties = ["rating"],
    };

    private static readonly FunctionDefinition Output = new() { Id = FunctionTypeId.Parse("dcad/io-pwm"), Points = ["Q"], Io = IoKind.PwmOut };

    private static readonly FunctionDefinition Input = new() { Id = FunctionTypeId.Parse("dcad/io-di"), Points = ["I"], Io = IoKind.DigitalIn };

    private static DeviceFunction FuseFunction(string a = "1", string b = "2") => new()
    {
        Type = Fuse.Id,
        Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", a)), new("2", new("P", b))]),
    };

    private static ProjectDocument WithBlocks() => Empty() with
    {
        LocalFunctionTypes = ValueDictionary.FromValues([Fuse, Output, Input], t => t.Id),
    };

    private static ProjectDocument WithFuse() =>
        WithBlocks().Run(new AddDevice(new Device { Id = D(1), Tag = "F1" })).Run(new AddFunction(D(1), "fuse", FuseFunction()));

    [Fact]
    public void SymbolFirst_OfABlock_GivesItsRequiredPointsOnPortP_WithACounterOnAClash()
    {
        // P8: *Add function…* gives a device with no part one more function of a block - as a symbol of it would.
        var device = WithFuse().Devices[D(1)];
        var optional = Fuse with { Points = ["1", "2", "3"], Optional = ["3"] };

        var (id, function) = SymbolFirst.Function(device, optional);

        Assert.Equal("fuse2", id);
        Assert.Equal(["1", "2"], function.Points.Keys);
        Assert.Equal([new LocalPinRef("P", "1.2"), new LocalPinRef("P", "2.2")], function.Points.Values);
        Assert.Equal(Fuse.Id, function.Type);
    }

    [Fact]
    public void ADeviceWithNoPart_HasThePinsOfItsFunctions()
    {
        var document = WithFuse();
        var device = document.Devices[D(1)];

        Assert.Equal([new LocalPinRef("P", "1"), new LocalPinRef("P", "2")], DevicePins.Of(document, TestParts.Catalog, device));
        Assert.True(DevicePins.Has(document, TestParts.Catalog, device, new LocalPinRef("P", "2")));
        Assert.False(DevicePins.Has(document, TestParts.Catalog, device, new LocalPinRef("P", "3")));
    }

    [Fact]
    public void ADeviceWithNoPart_HasTheLinksOfItsBlocks()
    {
        var document = WithFuse();

        Assert.Equal(
            [new InternalLink(new("P", "1"), new("P", "2"), InternalLinkKind.Fuse)],
            DevicePins.Links(document, TestParts.Catalog, document.Devices[D(1)]));
    }

    [Fact]
    public void TheBodyOfADeviceWithNoPart_IsMadeOfItsFunctions_AndADevicesWithAPart_IsThePart()
    {
        var document = WithFuse()
            .Run(new SetFunction(D(1), "fuse", FuseFunction() with { Values = ValueDictionary.Create([new KeyValuePair<string, string>("rating", "20")]) }))
            .Run(new AddDevice(NewDevice(2, "K1", TestParts.Relay.Id)));

        Assert.True(DeviceParts.TryBody(document, TestParts.Catalog, document.Devices[D(1)], out var body));
        Assert.False(DeviceParts.TryMain(document, TestParts.Catalog, document.Devices[D(1)], out _));
        var function = Assert.Single(PartFunctions.Of(document, TestParts.Catalog, body));
        Assert.Equal(("fuse", Fuse.Id, "20"), (function.Id, function.Type, function.Values["rating"]));
        Assert.True(DeviceParts.TryBody(document, TestParts.Catalog, document.Devices[D(2)], out var relay));
        Assert.Same(TestParts.Relay, relay);
    }

    [Fact]
    public void AWire_LandsOnAPinOfAFunction()
    {
        var document = WithFuse().Run(new AddDevice(NewDevice(2, "K1", TestParts.Relay.Id)));

        document.Run(new AddWire(NewWire(1, "1", Pin(1, "P", "2"), Pin(2, "P", "30"))));
        document.Fails(new AddWire(NewWire(1, "1", Pin(1, "P", "9"), Pin(2, "P", "30"))), "WIRE_PIN_MISSING");
    }

    [Fact]
    public void AddFunction_RejectsADeviceWithAPart_AnIdTwice_AndAPinInTwoFunctions()
    {
        var document = WithFuse().Run(new AddDevice(NewDevice(2, "K1", TestParts.Relay.Id)));

        document.Fails(new AddFunction(D(2), "extra", FuseFunction()), "FUNCTION_DEVICE_HAS_PART");
        document.Fails(new AddFunction(D(1), "fuse", FuseFunction("3", "4")), "FUNCTION_EXISTS");
        document.Fails(new AddFunction(D(1), "second", FuseFunction("2", "3")), "DEVICE_FUNCTION_PIN_SHARED");
        document.Fails(new AddFunction(D(1), "half", FuseFunction() with { Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "3"))]) }), "DEVICE_FUNCTION_POINTS");
    }

    [Fact]
    public void RemoveFunction_TakesItsPins_UnlessASymbolOrAWireUsesThem()
    {
        var document = WithFuse().Run(new AddSheet(NewSheet(1, 1)));

        Assert.Empty(document.Run(new RemoveFunction(D(1), "fuse")).Devices[D(1)].Functions);
        var placed = document.Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "fuse" }));
        placed.Fails(new RemoveFunction(D(1), "fuse"), "FUNCTION_IN_USE");
        var wired = document.Run(new AddDevice(NewDevice(2, "K1", TestParts.Relay.Id))).Run(new AddWire(NewWire(1, "1", Pin(1, "P", "2"), Pin(2, "P", "30"))));
        wired.Fails(new RemoveFunction(D(1), "fuse"), "FUNCTION_IN_USE");
        document.Fails(new RemoveFunction(D(1), "nothing"), "FUNCTION_NOT_FOUND");
    }

    [Fact]
    public void SetFunction_KeepsThePoints_AndAPartsFunctionMayTakeOnlyAnAlternativeType()
    {
        var channel = new PartFunction
        {
            Id = "ls1",
            Type = Output.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("X1", "1"))]),
        };
        var ecu = TestParts.Ecu with { Functions = [channel] };
        var document = (WithFuse() with { LocalParts = ValueDictionary.FromValues([ecu], p => p.Id) }).Run(new AddDevice(NewDevice(2, "A1", ecu.Id)));
        var configured = document.Devices[D(2)].Functions["ls1"];

        var signal = document.Run(new SetFunction(D(2), "ls1", configured with { Signal = "HORN", Load = D(1), Notes = "relay" })).Devices[D(2)].Functions["ls1"];
        Assert.Equal(("HORN", (DeviceId?)D(1), "relay"), (signal.Signal, signal.Load, signal.Notes));
        document.Fails(new SetFunction(D(2), "ls1", configured with { Type = Input.Id }), "DEVICE_FUNCTION_NOT_IN_PART");
        document.Fails(new SetFunction(D(1), "fuse", FuseFunction("5", "6")), "FUNCTION_POINTS_CHANGED");
        document.Fails(new SetFunction(D(1), "nothing", FuseFunction()), "FUNCTION_NOT_FOUND");
    }

    [Fact]
    public void AnAlternativeType_IsAcceptedOnADeviceWithAPart()
    {
        var alternative = new FunctionDefinition { Id = FunctionTypeId.Parse("dcad/io-do-ls"), Points = ["Q"], Io = IoKind.LowSideOut };
        var channel = new PartFunction
        {
            Id = "ls1",
            Type = Output.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("X1", "1"))]),
            Alternatives = [alternative.Id],
        };
        var ecu = TestParts.Ecu with { Functions = [channel] };
        var document = (WithBlocks() with { LocalParts = ValueDictionary.FromValues([ecu], p => p.Id) }).Run(new AddDevice(NewDevice(2, "A1", ecu.Id)));
        var configured = document.Devices[D(2)].Functions["ls1"];

        Assert.Equal(alternative.Id, document.Run(new SetFunction(D(2), "ls1", configured with { Type = alternative.Id })).Devices[D(2)].Functions["ls1"].Type);
    }

    [Fact]
    public void PlaceFunction_AddsTheFunctionAndItsSymbolInOneStep()
    {
        var document = WithBlocks().Run(new AddDevice(new Device { Id = D(1), Tag = "F1" })).Run(new AddSheet(NewSheet(1, 1)));

        var placed = document.Run(new PlaceFunction(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "fuse" }, FuseFunction()));

        Assert.Equal(Fuse.Id, placed.Devices[D(1)].Functions["fuse"].Type);
        Assert.Equal("fuse", placed.Sheets[S(1)].Symbols[Sym(1)].Function);
        placed.Fails(new PlaceFunction(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Function = "fuse" }), "SYMBOL_FUNCTION_TWICE");
    }
}
