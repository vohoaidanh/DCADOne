// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>CR-54: what wires land on at a device - its part's ports say it; with no part its functions' type, or the engineer.</summary>
public sealed class DeviceConnectionTests
{
    private static readonly FunctionDefinition Battery = new() { Id = FunctionTypeId.Parse("test/battery"), Points = ["+", "-"], Connection = PortKind.Stud };

    private static readonly FunctionDefinition Sensor = new() { Id = FunctionTypeId.Parse("test/sensor"), Points = ["1", "2"] };

    private static readonly InMemoryPartCatalog Library = new([TestParts.Lamp], functionTypes: [Battery, Sensor]);

    private static Device WithNoPart(FunctionDefinition type) => new()
    {
        Id = D(1),
        Tag = "G1",
        Functions = ValueDictionary<string, DeviceFunction>.Empty.SetItem("f1", new DeviceFunction
        {
            Type = type.Id,
            Points = ValueDictionary.Create(type.Points.Select((p, i) => new KeyValuePair<string, LocalPinRef>(p, new LocalPinRef("P", $"{i + 1}")))),
        }),
    };

    [Fact]
    public void ADeviceWithNoPart_IsConnectedAsItsKindSays_ElseByAConnector()
    {
        Assert.Equal(PortKind.Stud, DeviceParts.ConnectionOf(Empty(), Library, WithNoPart(Battery)));
        Assert.Equal(PortKind.Connector, DeviceParts.ConnectionOf(Empty(), Library, WithNoPart(Sensor)));

        Assert.True(DeviceParts.TryBody(Empty(), Library, WithNoPart(Battery), out var body));
        Assert.Equal((PortKind.Stud, 2), (Assert.Single(body.ConnectionPoints).Kind, body.ConnectionPoints[0].Pins.Count));
    }

    [Fact]
    public void WhatTheEngineerSays_Wins_AndLeavingItOut_FollowsTheKindAgain()
    {
        var said = WithNoPart(Battery) with { Connection = PortKind.Blade };

        Assert.Equal(PortKind.Blade, DeviceParts.ConnectionOf(Empty(), Library, said));
        Assert.Equal(PortKind.Stud, DeviceParts.ConnectionOf(Empty(), Library, said with { Connection = null }));
    }

    [Fact]
    public void AProjectsOldCopyOfTheKind_SaysNothing_SoTheLibraryIsAsked()
    {
        var old = Empty() with { LocalFunctionTypes = ValueDictionary<FunctionTypeId, FunctionDefinition>.Empty.SetItem(Battery.Id, Battery with { Connection = null }) };
        var own = Empty() with { LocalFunctionTypes = ValueDictionary<FunctionTypeId, FunctionDefinition>.Empty.SetItem(Battery.Id, Battery with { Connection = PortKind.Blade }) };

        Assert.Equal(PortKind.Stud, DeviceParts.ConnectionOf(old, Library, WithNoPart(Battery)));
        Assert.Equal(PortKind.Blade, DeviceParts.ConnectionOf(own, Library, WithNoPart(Battery)));
    }

    [Fact]
    public void APart_SaysItByItsPorts_WhateverWasSaidBefore()
    {
        var device = NewDevice(1, "E1", TestParts.Lamp.Id) with { Connection = PortKind.Stud };

        Assert.Equal(TestParts.Lamp.ConnectionPoints[0].Kind, DeviceParts.ConnectionOf(Empty(), Library, device));
    }

    [Fact]
    public void ANewPartOfAGroup_StartsWithWhatItsFirstPieceLandsOn()
    {
        var group = new ProductGroup { Id = ProductGroupId.Parse("test/battery"), Functions = [Battery.Id] };
        var catalog = new InMemoryPartCatalog([], functionTypes: [Battery], productGroups: [group]);

        var part = ProductGroups.NewPart(catalog, group.Id, PartId.Parse("acme/b1"), "ACME", "B1");

        Assert.Equal(PortKind.Stud, Assert.Single(part.ConnectionPoints).Kind);
    }
}
