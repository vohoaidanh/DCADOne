// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Electrical;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>CR-31: the rows of the I/O list and the ECU pinout, and the one place a channel's load and status are found.</summary>
public sealed class ElectricalTablesTests
{
    private static readonly Part Solenoid = new()
    {
        Id = PartId.Parse("test/solenoid"),
        Manufacturer = "Test",
        Mpn = "solenoid",
        Group = ProductGroupId.Lamp,
        Properties = ValueDictionary.Create([new KeyValuePair<string, string>(IoList.RatedCurrentKey, "3")]),
        ConnectionPoints = [new PortDef { Id = "X1", Kind = PortKind.Connector, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
    };

    private static readonly InMemoryPartCatalog Catalog = new([.. TestParts.Catalog.Parts, Solenoid], [], functionTypes: TestParts.Catalog.FunctionTypes);

    private static readonly CommandContext WithSolenoid = new(Catalog);

    // ECU A1 (D1): pin 1 high side 10 A to lamp E1 (D2), pin 2 low side 2 A to solenoid Y1 (D3); pins 3, 4 CAN free.
    private static ProjectDocument Project()
    {
        var document = Empty();
        foreach (IDocumentCommand command in new IDocumentCommand[]
        {
            new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)),
            new AddDevice(NewDevice(2, "E1", TestParts.Lamp.Id)),
            new AddDevice(NewDevice(3, "Y1", Solenoid.Id)),
            new AddWire(NewWire(1, "10", Pin(1, "X1", "1"), Pin(2, "X1", "1")) with { SignalName = "LAMP_FRONT" }),
            new AddWire(NewWire(2, "11", Pin(1, "X1", "2"), Pin(3, "X1", "1"))),
        })
        {
            var result = command.Apply(document, WithSolenoid);
            Assert.True(result.Succeeded, result.ToString());
            document = result.Document;
        }

        return document;
    }

    // ADR 0023 §8: a channel is a function of the ECU; the project sets it with SetFunction.
    private static ProjectDocument Assign(ProjectDocument document, string channel, Func<DeviceFunction, DeviceFunction> change)
    {
        var result = new SetFunction(D(1), channel, change(document.Devices[D(1)].Functions[channel])).Apply(document, WithSolenoid);
        Assert.True(result.Succeeded, result.ToString());
        return result.Document;
    }

    [Fact]
    public void TheIoList_HasEveryChannelOfEveryController_WithItsLoadFoundFromTheWiring()
    {
        var rows = IoList.Build(Project(), Catalog);

        Assert.Equal(["out1", "out2", "can"], rows.Select(r => r.Function));
        Assert.Equal("X1.3, X1.4", rows[2].PinText);
        var lamp = rows[0];
        Assert.Equal(("A1", "CH1", IoKind.HighSideOut, "LAMP_FRONT", "E1", true), (lamp.DeviceTag, lamp.Channel.Name, lamp.Kind, lamp.Signal, lamp.LoadTag, lamp.LoadFromWiring));
        Assert.Equal(IoStatus.Ok, lamp.Status);
        Assert.Null(lamp.LoadCurrentA); // the lamp says no current
        Assert.Equal(10, lamp.RatingA);
        Assert.Equal(IoStatus.Free, rows[2].Status);
    }

    [Fact]
    public void ALoadDrawingMoreThanTheChannelGives_IsOverRating_FromItsPartsRatedCurrent()
    {
        var solenoid = IoList.Build(Project(), Catalog)[1];

        Assert.Equal(("Y1", 3.0, 2.0), (solenoid.LoadTag, solenoid.LoadCurrentA!.Value, solenoid.RatingA!.Value));
        Assert.Equal(IoStatus.OverRating, solenoid.Status);
    }

    [Fact]
    public void TheChannelsFunction_GivesTheKindSignalLoadAndCurrent()
    {
        var document = Assign(Project(), "out2", f => f with
        {
            Signal = "VALVE",
            Notes = "ramp",
            Values = ValueDictionary.Create([new KeyValuePair<string, string>(DeviceIo.LoadCurrent, "1.5")]),
        });
        document = Assign(document, "out1", f => f with { Type = TestParts.Pwm.Id });

        var rows = IoList.Build(document, Catalog);

        Assert.Equal(("VALVE", 1.5, IoStatus.Ok, "ramp", true), (rows[1].Signal, rows[1].LoadCurrentA!.Value, rows[1].Status, rows[1].Notes, rows[1].LoadCurrentGiven));
        Assert.Equal((IoKind.PwmOut, true), (rows[0].Kind, rows[0].IsAssigned));
    }

    [Fact]
    public void ThePinout_ListsEveryPinOfTheController_WithItsWiresAndWhereTheyGo()
    {
        var rows = Pinout.Build(Project(), Catalog, D(1));

        Assert.Equal(["1", "2", "3", "4", "5", "6"], rows.Select(r => r.Pin.Pin));
        var first = rows[0];
        Assert.Equal(("X1", "CH1", "10", "E1.X1.1", 0.5, "RD"), (first.Pin.Port, first.ChannelName, first.Wires, first.GoesTo, first.CsaMm2!.Value, first.Colour));
        Assert.True(first.IsWired);
        Assert.False(rows[4].IsWired);
        Assert.Equal(PinRole.Power, rows[4].Function);
    }

    [Fact]
    public void ADevicesBusPins_AreItsCanChannels_AndItsDefaultMemberTakesTheirPair()
    {
        var document = Project();
        var ecu = document.Devices[D(1)];

        Assert.Equal(["3", "4"], Networks.BusPins(document, Catalog, ecu).Select(p => p.Pin.Pin));
        Assert.Equal([D(1)], Networks.Candidates(document, Catalog, BusKind.CanFd).Select(d => d.Id)); // CAN pins fit CAN FD
        Assert.Empty(Networks.Candidates(document, Catalog, BusKind.Lin));
        Assert.Equal(new BusMember(D(1), new("X1", "3"), new("X1", "4")), Networks.DefaultMember(document, Catalog, ecu, BusKind.Can));
    }

    [Fact]
    public void ANetworksChecks_SayTheTerminationsItLacks_AndItsUnwiredPins()
    {
        var document = Project();
        var network = new BusNetwork { Id = Nw(1), Name = "CAN1", Kind = BusKind.Can };

        Assert.Equal([NetworkIssueKind.NoMembers, NetworkIssueKind.TerminationCount], Networks.Check(document, network).Select(i => i.Kind));

        network = network with
        {
            Members = [new BusMember(D(1), new("X1", "3"), new("X1", "4"))],
            Terminations = [new BusTermination(D(1), 120), new BusTermination(null, 120)],
        };
        var issues = Networks.Check(document, network);

        Assert.Equal([("A1", "X1.3"), ("A1", "X1.4")], issues.Select(i => (i.Device, i.Pin)));
        Assert.All(issues, i => Assert.Equal(NetworkIssueKind.PinNotWired, i.Kind));
    }

    [Fact]
    public void Controllers_AreTheDevicesWhosePartHasChannels()
    {
        Assert.Equal([D(1)], IoList.Controllers(Project(), Catalog).Select(d => d.Id));
    }
}
