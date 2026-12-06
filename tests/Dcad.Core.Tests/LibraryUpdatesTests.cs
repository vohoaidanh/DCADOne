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

/// <summary>S6 a (LB-30 core): what the project holds older than its library, how a pin is used, the update with a pin
/// map that may drop wires, and the project symbol update.</summary>
public sealed class LibraryUpdatesTests
{
    private static Part Lamp(int revision, params string[] pins) => TestParts.Lamp with
    {
        SourceLibrary = "acme",
        Revision = revision,
        ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [.. pins.Select(id => new PinDef { Id = id })] }],
    };

    private static ProjectDocument WithLamp(Part local) =>
        Empty().Run(new AddLocalPart(local))
            .Run(new AddDevice(NewDevice(1, "E1", local.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", local.Id)))
            .Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "2"), Pin(2, "X1", "1"))));

    [Fact]
    public void Find_ListsAProjectPartOlderThanItsSource_NotOneFromAnotherSource()
    {
        var document = WithLamp(Lamp(1, "1", "2"));
        var newer = Lamp(3, "1", "2", "3");

        var update = Assert.Single(LibraryUpdates.Find(document, new InMemoryPartCatalog([newer])));
        Assert.Equal((TestParts.Lamp.Id, 1, 3), (update.Old!.Id, update.Old.Revision, update.New!.Revision));
        Assert.Equal([new LocalPinRef("X1", "3")], update.Diff!.Added);

        Assert.Empty(LibraryUpdates.Find(document, new InMemoryPartCatalog([newer with { SourceLibrary = "other" }])));
        Assert.Empty(LibraryUpdates.Find(document, new InMemoryPartCatalog([Lamp(1, "1", "2")])));
    }

    [Fact]
    public void Find_ListsAnOlderProjectSymbol()
    {
        var symbol = TestParts.RelayCoil with { SourceLibrary = "acme", Revision = 1 };
        var document = Empty().Run(new AddLocalSymbol(symbol));

        var update = Assert.Single(LibraryUpdates.Find(document, new InMemoryPartCatalog([], [symbol with { Revision = 2 }])));

        Assert.Equal((symbol.Id, 2), (update.OldSymbol!.Id, update.NewSymbol!.Revision));
    }

    [Fact]
    public void PinUses_CountsTheWiresOnAPin_OfEveryDeviceOfThePart()
    {
        var document = WithLamp(Lamp(1, "1", "2"));

        Assert.Equal(1, LibraryUpdates.PinUses(document, TestParts.Lamp.Id, new LocalPinRef("X1", "2")));
        Assert.Equal(1, LibraryUpdates.PinUses(document, TestParts.Lamp.Id, new LocalPinRef("X1", "1")));
        Assert.Equal(0, LibraryUpdates.PinUses(document, TestParts.Lamp.Id, new LocalPinRef("X1", "9")));
    }

    [Fact]
    public void UpdateLocalPart_WithDropWires_RemovesTheWiresOnRemovedPins_OnlyThen()
    {
        var document = WithLamp(Lamp(1, "1", "2"));
        var newer = Lamp(2, "1");
        var map = PartDiff.Compare(document.LocalParts[newer.Id], newer).PinMap;

        document.Fails(new UpdateLocalPart(newer) { PinMap = map }, "CHANGE_PART_WIRES_ON_DROPPED_PINS");
        var updated = document.Run(new UpdateLocalPart(newer) { PinMap = map, DropWires = true });

        Assert.Empty(updated.Wires);
        Assert.Equal(2, updated.LocalParts[newer.Id].Revision);
        AssertValid(updated);
    }

    [Fact]
    public void UpdateLocalPart_WithAMapToAnotherPin_MovesTheWire()
    {
        var document = WithLamp(Lamp(1, "1", "2"));
        var newer = Lamp(2, "1", "3");
        var map = PartDiff.Compare(document.LocalParts[newer.Id], newer).PinMap.SetItem(new LocalPinRef("X1", "2"), new LocalPinRef("X1", "3"));

        var updated = document.Run(new UpdateLocalPart(newer) { PinMap = map });

        Assert.Equal(Pin(1, "X1", "3"), updated.Wires[W(1)].A);
    }

    [Fact]
    public void UpdateLocalPart_RefusesToDropAnIoAssignment_UnlessAskedTo()
    {
        var local = Lamp(1, "1", "2") with
        {
            ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2", Io = new IoChannel { Kind = IoKind.DigitalIn } }] }],
        };
        var document = Empty().Run(new AddLocalPart(local)).Run(new AddDevice(NewDevice(1, "E1", local.Id) with
        {
            IoAssignments = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<LocalPinRef, IoAssignment>(new("X1", "2"),
                new IoAssignment { Pin = new("X1", "2"), ConfiguredKind = IoKind.DigitalIn })]),
        }));
        var newer = Lamp(2, "1");
        var map = PartDiff.Compare(local, newer).PinMap;

        document.Fails(new UpdateLocalPart(newer) { PinMap = map }, "PART_PIN_IN_USE");
        Assert.Equal(1, LibraryUpdates.PinUses(document, local.Id, new LocalPinRef("X1", "2")));
        Assert.Empty(document.Run(new UpdateLocalPart(newer) { PinMap = map, DropWires = true }).Devices[D(1)].IoAssignments);
    }

    [Fact]
    public void UpdateLocalSymbol_ReplacesTheProjectsCopy_AndNeedsIt()
    {
        var symbol = TestParts.RelayCoil with { SourceLibrary = "acme" };
        var document = Empty().Run(new AddLocalSymbol(symbol));

        var updated = document.Run(new UpdateLocalSymbol(symbol with { Revision = 2 }));

        Assert.Equal(2, updated.LocalSymbols[symbol.Id].Revision);
        Empty().Fails(new UpdateLocalSymbol(symbol), "SYMBOL_NOT_FOUND");
    }

    [Fact]
    public void PartDiff_PairsARename_OnlyWhenThePinKeepsItsName()
    {
        PinDef P(string id, string name) => new() { Id = id, Name = name };
        Part With(params PinDef[] pins) => TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [.. pins] }] };

        var renamed = PartDiff.Compare(With(P("1", "A"), P("2", "B")), With(P("1", "A"), P("2b", "B")));
        var replaced = PartDiff.Compare(With(P("1", "A"), P("2", "B")), With(P("1", "A"), P("3", "C")));

        Assert.Single(renamed.Renamed);
        Assert.Empty(replaced.Renamed);
        Assert.Equal([new LocalPinRef("X1", "2")], replaced.Removed);
    }
}
