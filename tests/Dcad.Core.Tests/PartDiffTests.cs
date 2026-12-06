// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>D-79 (pulled forward by CR-14, K-06): what changed between two versions of a part, and the save of a part the
/// project uses whose pins were renamed - the devices and their wires follow.</summary>
public sealed class PartDiffTests
{
    private static Part WithPins(params string[] ids) => TestParts.Lamp with
    {
        ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [.. ids.Select(id => new PinDef { Id = id })] }],
    };

    [Fact]
    public void Compare_PairsAPinRenamedInPlace_AndNamesTheRemovedAndAddedOnes()
    {
        var diff = PartDiff.Compare(WithPins("1", "2", "3"), WithPins("1", "B", "4", "5") with { Description = "changed" });

        Assert.Equal([new PinRename(new("X1", "2"), new("X1", "B")), new PinRename(new("X1", "3"), new("X1", "4"))], diff.Renamed);
        Assert.Empty(diff.Removed);
        Assert.Equal([new LocalPinRef("X1", "5")], diff.Added);
        Assert.True(diff.FieldsChanged);
        Assert.Equal(new LocalPinRef("X1", "B"), diff.PinMap[new("X1", "2")]);
        Assert.Equal(new LocalPinRef("X1", "1"), diff.PinMap[new("X1", "1")]);
    }

    [Fact]
    public void Compare_NamesARemovedPin_AndLeavesItOutOfThePinMap()
    {
        var diff = PartDiff.Compare(WithPins("1", "2", "3"), WithPins("1", "2"));

        Assert.Equal([new LocalPinRef("X1", "3")], diff.Removed);
        Assert.False(diff.PinMap.ContainsKey(new("X1", "3")));
        Assert.True(diff.PinsChanged);
        Assert.False(PartDiff.Compare(TestParts.Lamp, TestParts.Lamp).PinsChanged);
    }

    private static ProjectDocument LampWithWire()
    {
        var document = Empty().Run(new AddLocalPart(WithPins("1", "2")))
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)));
        return document.Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "2"), Pin(2, "X1", "1"))));
    }

    [Fact]
    public void UpdateLocalPart_WithAPinMap_RenamesAUsedPin_AndTheWiresMoveToIt()
    {
        var renamed = WithPins("1", "2b");

        var document = LampWithWire().Run(new UpdateLocalPart(renamed) { PinMap = PartDiff.Compare(WithPins("1", "2"), renamed).PinMap });

        Assert.Equal(renamed, document.LocalParts[TestParts.Lamp.Id]);
        Assert.Equal(Pin(1, "X1", "2b"), document.Wires[W(1)].A);
        Assert.Equal(Pin(2, "X1", "1"), document.Wires[W(1)].B);
        AssertValid(document);
    }

    [Fact]
    public void UpdateLocalPart_WithAPinMap_NeverDropsAWire_OnARemovedPin()
    {
        var removed = WithPins("1");

        LampWithWire().Fails(new UpdateLocalPart(removed) { PinMap = PartDiff.Compare(WithPins("1", "2"), removed).PinMap }, "CHANGE_PART_WIRES_ON_DROPPED_PINS");
    }
}
