// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>
/// ADR 0023 §3 (step P6 c2): a splice, a ground point and an inline connector are devices with no part whose functions are
/// connection blocks - one per place drawn, all places one node; an inline connector one function per mated cavity.
/// </summary>
public sealed class ConnectionDeviceTests
{
    [Fact]
    public void ASplice_HasThePinsOfItsPoints_AllShorted()
    {
        var document = Empty().Run(new AddDevice(NewSplice(1, "SP1", 3)));
        var splice = document.Devices[D(1)];

        Assert.Equal(["1", "2", "3"], DevicePins.Of(document, TestParts.Catalog, splice).Select(p => p.Pin));
        Assert.True(Connected(document, splice, new("P", "1"), new("P", "2"), new("P", "3")));
        Assert.True(ConnectionDevices.Is(splice, FunctionTypes.Splice));
    }

    [Fact]
    public void AGroundPointDrawnInTwoPlaces_IsOneNode_ItsNewPlaceTakesTheNextPins()
    {
        var first = NewGround(1, "GP1", 2);
        var device = first with { Functions = first.Functions.SetItem(ConnectionDevices.NextId(first), ConnectionDevices.Place(first, FunctionTypes.GroundPoint, 1)) };
        var document = Empty().Run(new AddDevice(device));

        Assert.Equal(["1", "2"], device.Functions.Keys);
        Assert.Equal(new LocalPinRef("P", "3"), device.Functions["2"].Points["1"]);
        Assert.True(Connected(document, device, new("P", "1"), new("P", "2"), new("P", "3")));
    }

    [Fact]
    public void AnInlineConnector_JoinsEachCavityToItsMate_AndNothingElse()
    {
        var document = Empty().Run(new AddDevice(ConnectionDevices.Inline(D(1), "X10", 2)));
        var inline = document.Devices[D(1)];

        Assert.Equal(4, DevicePins.Of(document, TestParts.Catalog, inline).Count);
        Assert.Equal(
            [new InternalLink(new("M", "1"), new("F", "1"), InternalLinkKind.Short), new InternalLink(new("M", "2"), new("F", "2"), InternalLinkKind.Short)],
            DevicePins.Links(document, TestParts.Catalog, inline));
    }

    [Fact]
    public void APlace_ShowsThePointsOfItsFunction()
    {
        var first = NewGround(1, "GP1", 2);
        var device = first with { Functions = first.Functions.SetItem("2", ConnectionDevices.Place(first, FunctionTypes.GroundPoint, 1)) };
        var document = Empty().Run(new AddDevice(device)).Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "1" }));
        Assert.True(DeviceParts.TryBody(document, TestParts.Catalog, device, out var body));

        var shown = SymbolResolver.ShownPins(document, TestParts.Catalog, body, device, document.Sheets[S(1)].Symbols[Sym(1)]);

        Assert.Equal([new LocalPinRef("P", "1"), new LocalPinRef("P", "2")], shown);
        Assert.Equal(["1"], SymbolResolver.PlacedRoles(document, TestParts.Catalog, D(1)));
    }

    [Fact]
    public void ADeviceWithAPartOrOtherFunctions_IsNotAConnectionDevice()
    {
        Assert.False(ConnectionDevices.Is(NewDevice(1, "K1", TestParts.Relay.Id)));
        Assert.False(ConnectionDevices.Is(new Device { Id = D(2), Tag = "A1" }));
        Assert.False(ConnectionDevices.Is(NewSplice(3, "SP1", 2), FunctionTypes.GroundPoint));
    }

    [Fact]
    public void AConnectionDevice_HasAHarnessConnectorPerPort_AndANewFunctionAddsItsPort()
    {
        var document = Empty().Run(new AddDevice(ConnectionDevices.Inline(D(1), "X10", 1)))
            .Run(new AddDevice(new Device { Id = D(2), Tag = "SP1" }));

        Assert.Equal(["F", "M"], document.Devices[D(1)].HarnessConnectors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("X10.M", document.Devices[D(1)].HarnessConnectors["M"].Tag);
        Assert.Empty(document.Devices[D(2)].HarnessConnectors);

        var added = document.Run(new AddFunction(D(2), "1", ConnectionDevices.Place(document.Devices[D(2)], FunctionTypes.Splice, 2)));

        Assert.Equal(["P"], added.Devices[D(2)].HarnessConnectors.Keys);
        Assert.Empty(added.Run(new RemoveFunction(D(2), "1")).Devices[D(2)].HarnessConnectors);
    }

    [Fact]
    public void AConnectionDevicesBody_IsInTheProductGroupOfItsBlock_AnyOtherInGeneric()
    {
        var box = new Device { Id = D(4), Tag = "A1", Functions = ValueDictionary.Create([new KeyValuePair<string, DeviceFunction>("box", new DeviceFunction { Type = FunctionTypes.BlackBox, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "1"))]) })]) };
        var document = Empty().Run(new AddDevice(NewSplice(1, "SP1", 2))).Run(new AddDevice(NewGround(2, "GP1", 1)))
            .Run(new AddDevice(ConnectionDevices.Inline(D(3), "X1", 1))).Run(new AddDevice(box));

        ProductGroupId Group(int n) => DeviceParts.TryBody(document, TestParts.Catalog, document.Devices[D(n)], out var body) ? body.Group : default;

        Assert.Equal(ProductGroupId.Splice, Group(1));
        Assert.Equal(ProductGroupId.GroundPoint, Group(2));
        Assert.Equal(ProductGroupId.InlineConnector, Group(3));
        Assert.Equal(ProductGroupId.Generic, Group(4));
    }

    private static bool Connected(ProjectDocument document, Device device, params LocalPinRef[] pins)
    {
        var groups = pins.ToDictionary(p => p, p => p);
        LocalPinRef Root(LocalPinRef p) => groups[p] == p ? p : Root(groups[p]);
        foreach (var link in DevicePins.Links(document, TestParts.Catalog, device))
        {
            groups[Root(link.A)] = Root(link.B);
        }

        return pins.Select(Root).Distinct().Count() == 1;
    }
}
