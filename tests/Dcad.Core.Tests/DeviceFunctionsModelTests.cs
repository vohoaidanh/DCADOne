// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>ADR 0023 §3 (step P5): a device stores its parts and its functions; a placed symbol draws one function, once.</summary>
public sealed class DeviceFunctionsModelTests
{
    private static ProjectDocument WithRelayAndSheet() =>
        Empty().Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id))).Run(new AddSheet(NewSheet(1, 1)));

    [Fact]
    public void AddingADevice_GivesItThePartsFunctions()
    {
        var device = WithRelayAndSheet().Devices[D(1)];

        Assert.Equal(TestParts.Relay.Functions.Select(f => f.Id).Order(), device.Functions.Keys);
        Assert.All(TestParts.Relay.Functions, f =>
        {
            var function = device.Functions[f.Id];
            Assert.Equal((f.Type, f.Points, f.Id), (function.Type, function.Points, function.PartFunction));
        });
        Assert.Equal([new DevicePart(TestParts.Relay.Id)], device.Parts);
    }

    [Fact]
    public void ASymbol_DrawsAFunctionOfItsDevice_AndAFunctionIsDrawnOnce()
    {
        var document = WithRelayAndSheet().Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil" }));

        document.Fails(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Function = "coil" }), "SYMBOL_FUNCTION_TWICE");
        document.Fails(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(3), DeviceId = D(1), Function = "brake" }), "SYMBOL_FUNCTION_MISSING");
    }

    [Fact]
    public void AFunctionTheMainPartDoesNotHave_OrAZeroQuantity_IsRejected()
    {
        var document = WithRelayAndSheet();
        var device = document.Devices[D(1)];
        var foreign = device with { Functions = device.Functions.SetItem("extra", new DeviceFunction { Type = FunctionTypes.BlackBox, PartFunction = "extra" }) };

        document.Fails(new UpdateDevice(foreign), "DEVICE_FUNCTION_NOT_IN_PART");
        document.Fails(new UpdateDevice(device with { Parts = [new DevicePart(TestParts.Relay.Id, 0)] }), "DEVICE_PART_QUANTITY");
    }

    [Fact]
    public void ADeviceWithNoPart_IsValid()
    {
        var document = Empty().Run(new AddDevice(new Device { Id = D(1), Tag = "K1" }));

        Assert.Empty(document.Devices[D(1)].Parts);
        Assert.Empty(DocumentValidator.Validate(document, TestParts.Catalog));
    }

    [Fact]
    public void GivingADeviceAnotherPart_GivesItThatPartsFunctions_AndASymbolOfAGoneFunctionShowsTheBox()
    {
        var document = WithRelayAndSheet().Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil" }));

        var changed = document.Run(new UpdateDevice(document.Devices[D(1)] with { Parts = DeviceParts.Only(TestParts.Lamp.Id) }));

        Assert.Equal(TestParts.Lamp.Functions.Select(f => f.Id).Order(), changed.Devices[D(1)].Functions.Keys);
        Assert.Null(changed.Sheets[S(1)].Symbols[Sym(1)].Function);
    }

    [Fact]
    public void GivingADeviceAnotherPart_WithItsFunctionsCopied_StillGivesItTheNewPartsFunctions()
    {
        var device = WithRelayAndSheet().Devices[D(1)];
        var copied = device with { Parts = DeviceParts.Only(TestParts.Lamp.Id), Functions = ValueDictionary.Create(device.Functions) };

        var changed = WithRelayAndSheet().Run(new UpdateDevice(copied));

        Assert.Equal(TestParts.Lamp.Functions.Select(f => f.Id).Order(), changed.Devices[D(1)].Functions.Keys);
    }

    [Fact]
    public void ADeviceWithNoPart_HasItsSymbolsDrawItsOwnFunctions_Once()
    {
        var device = new Device
        {
            Id = D(1),
            Tag = "A1",
            Functions = ValueDictionary.Create([new KeyValuePair<string, DeviceFunction>("box", new DeviceFunction { Type = FunctionTypes.BlackBox })]),
        };
        var document = Empty().Run(new AddDevice(device)).Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "box" }));

        document.Fails(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Function = "box" }), "SYMBOL_FUNCTION_TWICE");
        document.Fails(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(3), DeviceId = D(1), Function = "other" }), "SYMBOL_FUNCTION_MISSING");
    }

    [Fact]
    public void WithMain_KeepsHowManyOfTheMainPart_WhenThePartStays()
    {
        var device = new Device { Id = D(1), Tag = "K1", Parts = [new DevicePart(TestParts.Relay.Id, 2)] };

        Assert.Equal([new DevicePart(TestParts.Relay.Id, 2)], DeviceParts.WithMain(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), InMemoryPartCatalog.Empty, device, TestParts.Relay).Parts);
        Assert.Equal([new DevicePart(TestParts.Lamp.Id)], DeviceParts.WithMain(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), InMemoryPartCatalog.Empty, device, TestParts.Lamp).Parts);
    }

    [Fact]
    public void TheGroupOfABuiltInPartInUse_IsCopiedIntoTheProject()
    {
        var electrical = new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device };
        var other = new ProductGroup { Id = ProductGroupId.Generic, TagPrefix = "A" };
        var context = new CommandContext(new InMemoryPartCatalog([], [], productGroups: [electrical, other]));

        var document = new AddDevice(NewDevice(1, "A1", BuiltInParts.Generic2Pin)).Apply(Empty(), context).Document!;

        Assert.Equal([electrical.Id, other.Id], document.LocalProductGroups.Keys);
    }

    [Fact]
    public void TheFunctionTypesAndProductGroupsInUse_AreCopiedIntoTheProject()
    {
        var coil = new FunctionDefinition { Id = TestParts.Relay.Functions[0].Type, Points = ["85", "86"] };
        var electrical = new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device };
        var relays = new ProductGroup { Id = ProductGroupId.Relay, TagPrefix = "K" };
        var relay = TestParts.Relay with { Group = ProductGroupId.Relay };
        var context = new CommandContext(new InMemoryPartCatalog([relay], TestParts.Catalog.Symbols, functionTypes: [coil], productGroups: [electrical, relays]));

        var document = new AddDevice(NewDevice(1, "K1", relay.Id)).Apply(Empty(), context).Document!;

        Assert.Equal([coil.Id], document.LocalFunctionTypes.Keys);
        Assert.Equal([electrical.Id, relays.Id], document.LocalProductGroups.Keys);
    }
}
