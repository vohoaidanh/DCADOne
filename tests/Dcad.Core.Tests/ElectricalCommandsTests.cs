// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Electrical;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class ElectricalCommandsTests
{
    // ADR 0023 §8: an ECU channel is a function - SetFunction gives it a signal, a load, a load current or an alternative kind.
    private static DeviceFunction Channel(ProjectDocument doc, string id) => doc.Devices[D(Ecu)].Functions[id];

    [Fact]
    public void SetFunction_GivesAChannelItsSignalLoadAndAlternativeKind()
    {
        var doc = Build();
        doc = doc.Run(new Commands.Devices.SetFunction(D(Ecu), "out1", Channel(doc, "out1") with
        {
            Type = TestParts.Pwm.Id,
            Signal = "SIG",
            Load = D(Relay),
            Values = ValueDictionary.Create([new KeyValuePair<string, string>(DeviceIo.LoadCurrent, "0.2")]),
        }));

        var channel = DeviceIo.Of(doc, TestParts.Catalog, doc.Devices[D(Ecu)])[0];
        Assert.Equal((IoKind.PwmOut, "SIG", (DeviceId?)D(Relay), (double?)0.2), (channel.Kind, channel.Signal, channel.Load, channel.LoadCurrentA));
    }

    public static TheoryData<string, Func<DeviceFunction, DeviceFunction>, string> InvalidChannels => new()
    {
        { "kind not supported", f => f with { Type = TestParts.DigitalIn.Id }, "DEVICE_FUNCTION_NOT_IN_PART" },
        { "unknown load", f => f with { Load = D(99) }, "DEVICE_FUNCTION_LOAD_MISSING" },
        { "negative load", f => f with { Values = ValueDictionary.Create([new KeyValuePair<string, string>(DeviceIo.LoadCurrent, "-1")]) }, "DEVICE_FUNCTION_LOAD_INVALID" },
    };

    [Theory]
    [MemberData(nameof(InvalidChannels))]
    public void SetFunction_RejectsAnInvalidChannel(string name, Func<DeviceFunction, DeviceFunction> change, string code)
    {
        var doc = Build();
        Assert.NotEmpty(doc.Fails(new Commands.Devices.SetFunction(D(Ecu), "out1", change(Channel(doc, "out1"))), code));
        Assert.NotNull(name);
    }

    [Fact]
    public void DeletingALoad_ClearsItFromTheChannel()
    {
        var doc = Build();
        doc = doc.Run(new Commands.Devices.SetFunction(D(Ecu), "out1", Channel(doc, "out1") with { Load = D(Relay) }))
            .Run(new Commands.Devices.DeleteDevice(D(Relay)));

        Assert.Null(Channel(doc, "out1").Load);
    }

    private static ProjectDocument WithCanWires() =>
        Build()
            .Run(new AddWire(NewWire(10, "CAN_H", Pin(Ecu, "X1", "4"), Pin(Splice, "P", "1"))))
            .Run(new AddWire(NewWire(11, "CAN_L", Pin(Ecu, "X1", "5"), Pin(Splice, "P", "2"))));

    private static Cable NewCable(params (string Core, int Wire)[] cores) =>
        new()
        {
            Id = C(1),
            Tag = "C1",
            CablePartId = TestParts.CanCable.Id,
            Cores = ValueDictionary.Create(cores.Select(c => new KeyValuePair<string, WireId>(c.Core, W(c.Wire)))),
        };

    [Fact]
    public void AddCable_LinksWiresBothWays()
    {
        var doc = WithCanWires().Run(new AddCable(NewCable(("1", 10), ("2", 11)) with { ShieldA = Pin(Ecu, "X1", "6") }));

        Assert.Equal((C(1), "1"), (doc.Wires[W(10)].CableId!.Value, doc.Wires[W(10)].CoreId));
        AssertValid(doc);
        doc.Fails(new AddCable(NewCable()), "CABLE_ALREADY_EXISTS");
    }

    public static TheoryData<string, Cable, string> InvalidCables => new()
    {
        { "unknown core", NewCable(("9", 10)), "CABLE_CORE_UNKNOWN" },
        { "unknown wire", NewCable(("1", 99)), "CABLE_CORE_WIRE_MISSING" },
        { "unknown part", NewCable() with { CablePartId = PartId.Parse("x/y") }, "CABLE_PART_MISSING" },
        { "not a cable", NewCable() with { CablePartId = TestParts.Lamp.Id }, "CABLE_PART_NOT_CABLE" },
        { "empty tag", NewCable() with { Tag = "" }, "CABLE_TAG_EMPTY" },
        { "unknown shield pin", NewCable() with { ShieldB = Pin(Ecu, "X1", "99") }, "CABLE_SHIELD_PIN_MISSING" },
        { "unknown harness", NewCable() with { HarnessId = H(9) }, "CABLE_HARNESS_MISSING" },
        { "unknown option", NewCable() with { VariantExpr = "XENON" }, "VARIANT_UNKNOWN_OPTION" },
    };

    [Theory]
    [MemberData(nameof(InvalidCables))]
    public void AddCable_RejectsInvalidCables(string name, Cable cable, string code)
    {
        Assert.NotEmpty(WithCanWires().Fails(new AddCable(cable), code));
        Assert.NotNull(name);
    }

    [Fact]
    public void AssignCableCore_MovesWiresBetweenCores()
    {
        var doc = WithCanWires().Run(new AddCable(NewCable(("1", 10))));

        doc = doc.Run(new AssignCableCore(C(1), "2", W(10)));
        Assert.Equal("2", doc.Wires[W(10)].CoreId);
        Assert.False(doc.Cables[C(1)].Cores.ContainsKey("1"));

        doc = doc.Run(new AssignCableCore(C(1), "2", W(11)));
        Assert.Null(doc.Wires[W(10)].CableId);
        Assert.Equal(W(11), doc.Cables[C(1)].Cores["2"]);

        doc = doc.Run(new AssignCableCore(C(1), "2", null));
        Assert.Empty(doc.Cables[C(1)].Cores);
        doc.Fails(new AssignCableCore(C(1), "1", W(99)), "WIRE_NOT_FOUND");
        doc.Fails(new AssignCableCore(C(9), "1", W(10)), "CABLE_NOT_FOUND");
        doc.Fails(new AssignCableCore(C(1), "7", W(10)), "CABLE_CORE_UNKNOWN");
    }

    [Fact]
    public void UpdateWire_CannotBreakCableLink()
    {
        var doc = WithCanWires().Run(new AddCable(NewCable(("1", 10))));

        doc.Fails(new UpdateWire(doc.Wires[W(10)] with { CoreId = "2" }), "WIRE_CABLE_CORE_MISMATCH");
    }

    [Fact]
    public void DeleteCable_KeepsWires()
    {
        var doc = WithCanWires().Run(new AddCable(NewCable(("1", 10)))).Run(new DeleteCable(C(1)));

        Assert.Empty(doc.Cables);
        Assert.Null(doc.Wires[W(10)].CableId);
        doc.Fails(new DeleteCable(C(1)), "CABLE_NOT_FOUND");
    }

    private static BusNetwork Can1() => new()
    {
        Id = Net(1),
        Name = "CAN1",
        Kind = BusKind.Can,
        Members = [new BusMember(D(Ecu), new("X1", "4"), new("X1", "5"))],
        Terminations = [new BusTermination(null, 120), new BusTermination(D(Ecu), 120)],
    };

    [Fact]
    public void Networks_AddUpdateDelete()
    {
        var doc = Build().Run(new AddNetwork(Can1()));

        doc = doc.Run(new UpdateNetwork(doc.Networks[Net(1)] with { BitrateKbps = 250 }));
        Assert.Equal(250, doc.Networks[Net(1)].BitrateKbps);
        doc.Fails(new AddNetwork(Can1()), "NETWORK_ALREADY_EXISTS");
        doc.Fails(new AddNetwork(Can1() with { Id = Net(2), Name = "can1" }), "NETWORK_NAME_DUPLICATE");
        doc = doc.Run(new DeleteNetwork(Net(1)));
        Assert.Empty(doc.Networks);
        doc.Fails(new DeleteNetwork(Net(1)), "NETWORK_NOT_FOUND");
        doc.Fails(new UpdateNetwork(Can1()), "NETWORK_NOT_FOUND");
    }

    public static TheoryData<string, BusNetwork, string> InvalidNetworks => new()
    {
        { "empty name", Can1() with { Name = " " }, "NETWORK_NAME_EMPTY" },
        { "bad bitrate", Can1() with { BitrateKbps = 0 }, "NETWORK_BITRATE_INVALID" },
        { "bad data bitrate", Can1() with { DataBitrateKbps = -1 }, "NETWORK_BITRATE_INVALID" },
        { "unknown member pin", Can1() with { Members = [new BusMember(D(Ecu), new("X1", "99"), null)] }, "NETWORK_MEMBER_PIN_MISSING" },
        { "unknown member low pin", Can1() with { Members = [new BusMember(D(Ecu), new("X1", "4"), new("X1", "98"))] }, "NETWORK_MEMBER_PIN_MISSING" },
        { "unknown termination device", Can1() with { Terminations = [new BusTermination(D(99), 120)] }, "NETWORK_TERMINATION_DEVICE_MISSING" },
        { "bad termination", Can1() with { Terminations = [new BusTermination(null, 0)] }, "NETWORK_TERMINATION_INVALID" },
    };

    [Theory]
    [MemberData(nameof(InvalidNetworks))]
    public void AddNetwork_RejectsInvalidNetworks(string name, BusNetwork network, string code)
    {
        Assert.NotEmpty(Build().Fails(new AddNetwork(network), code));
        Assert.NotNull(name);
    }
}
