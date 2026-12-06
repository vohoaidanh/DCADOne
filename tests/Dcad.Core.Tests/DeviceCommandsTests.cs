// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Electrical;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class DeviceCommandsTests
{
    [Fact]
    public void SampleProject_IsValid() => AssertValid(Build());

    [Fact]
    public void AddDevice_CreatesOneHarnessConnectorPerPort()
    {
        var doc = Build();

        var lamp = doc.Devices[D(Lamp1)];
        var connector = Assert.Single(lamp.HarnessConnectors.Values);
        Assert.Equal("X1", connector.PortId);
        Assert.Equal("E1.X1", connector.Tag);
        Assert.Equal(TestParts.Housing2.Id, connector.HousingPartId);
        Assert.Null(doc.Devices[D(Relay)].HarnessConnectors["P"].HousingPartId);
        Assert.Equal(2, doc.Devices.Count(d => DeviceParts.MainId(d.Value)?.Manufacturer == "dcad"));
    }

    [Fact]
    public void AddDevice_RejectsDuplicateTagIgnoringCase() =>
        Build().Fails(new AddDevice(NewDevice(50, "k3", TestParts.Lamp.Id)), "DEVICE_TAG_DUPLICATE");

    [Fact]
    public void AddDevice_RejectsUnknownPart() =>
        Empty().Fails(new AddDevice(NewDevice(1, "X", PartId.Parse("acme/unknown"))), "DEVICE_PART_MISSING");

    [Fact]
    public void AddDevice_RejectsExistingId() =>
        Build().Fails(new AddDevice(NewDevice(Relay, "K99", TestParts.Lamp.Id)), "DEVICE_ALREADY_EXISTS");

    [Fact]
    public void AddDevice_RejectsMissingParentAndEmptyTag()
    {
        Empty().Fails(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id) with { ParentId = D(99) }), "DEVICE_PARENT_MISSING");
        Empty().Fails(new AddDevice(NewDevice(1, " ", TestParts.Relay.Id)), "DEVICE_TAG_EMPTY");
    }

    [Fact]
    public void AddDevice_ValidatesVariantExpression()
    {
        Build().Fails(new AddDevice(NewDevice(50, "E9", TestParts.Lamp.Id) with { VariantExpr = "LED &" }), "VARIANT_INVALID");
        Build().Fails(new AddDevice(NewDevice(50, "E9", TestParts.Lamp.Id) with { VariantExpr = "XENON" }), "VARIANT_UNKNOWN_OPTION");
    }

    [Fact]
    public void UpdateDevice_RejectsParentCycle()
    {
        var doc = Build().Run(new UpdateDevice(Build().Devices[D(Lamp1)] with { ParentId = D(Relay) }));

        doc.Fails(new UpdateDevice(doc.Devices[D(Relay)] with { ParentId = D(Lamp1) }), "DEVICE_PARENT_CYCLE");
    }

    [Fact]
    public void UpdateDevice_SyncsConnectorsWhenPartChanges()
    {
        var doc = Empty().Run(new AddDevice(NewDevice(1, "A1", TestParts.Lamp.Id)));

        doc = doc.Run(new UpdateDevice(doc.Devices[D(1)] with { Parts = DeviceParts.Only(TestParts.Relay.Id) }));

        Assert.Equal(["P"], doc.Devices[D(1)].HarnessConnectors.Keys.ToArray());
    }

    [Fact]
    public void UpdateDevice_RejectsPartChangeThatOrphansWires() =>
        Build().Fails(new UpdateDevice(Build().Devices[D(Lamp1)] with { Parts = DeviceParts.Only(TestParts.Relay.Id) }), "WIRE_PIN_MISSING");

    [Fact]
    public void UpdateDevice_RetagsDefaultConnectorTagsOnly()
    {
        var doc = Build();
        var lamp = doc.Devices[D(Lamp1)];

        doc = doc.Run(new UpdateDevice(lamp with { Tag = "E7" }));

        Assert.Equal("E7.X1", doc.Devices[D(Lamp1)].HarnessConnectors["X1"].Tag);
        Build().Fails(new UpdateDevice(NewDevice(99, "Z", TestParts.Lamp.Id)), "DEVICE_NOT_FOUND");
    }

    [Fact]
    public void RenameDeviceTag_KeepsCustomConnectorTags()
    {
        var doc = Build();
        var lamp = doc.Devices[D(Lamp1)];
        doc = doc.Run(new UpdateDevice(lamp with { HarnessConnectors = lamp.HarnessConnectors.Update("X1", c => c with { Tag = "HEADLAMP-L" }) }));

        doc = doc.Run(new RenameDeviceTag(D(Lamp1), " E11 "));

        Assert.Equal("E11", doc.Devices[D(Lamp1)].Tag);
        Assert.Equal("HEADLAMP-L", doc.Devices[D(Lamp1)].HarnessConnectors["X1"].Tag);
        doc.Fails(new RenameDeviceTag(D(Lamp2), "e11"), "DEVICE_TAG_DUPLICATE");
        doc.Fails(new RenameDeviceTag(D(99), "X"), "DEVICE_NOT_FOUND");
    }

    [Fact]
    public void DeleteDevice_CascadesToWiresSymbolsDrawingsAndReferences()
    {
        var doc = Build()
            .Run(new UpdateDevice(Build().Devices[D(Lamp2)] with { ParentId = D(Relay) }))
            .Run(new AssignIo(D(Ecu), new IoAssignment { Pin = new("X1", "1"), ConfiguredKind = Library.IoKind.HighSideOut, LoadDeviceId = D(Relay) }))
            .Run(new AddNetwork(new BusNetwork { Id = Net(1), Name = "CAN1", Members = [new BusMember(D(Relay), new("P", "30"), null)], Terminations = [new BusTermination(D(Relay), 120)] }));

        doc = doc.Run(new DeleteDevice(D(Relay)));

        Assert.False(doc.Devices.ContainsKey(D(Relay)));
        Assert.False(doc.Wires.ContainsKey(W(1)));
        Assert.False(doc.Wires.ContainsKey(W(3)));
        Assert.True(doc.Wires.ContainsKey(W(2)));
        Assert.False(doc.Sheets[S(1)].Symbols.ContainsKey(Sym(1)));
        Assert.Empty(doc.Sheets[S(1)].WireGraphics);
        Assert.Null(doc.Devices[D(Lamp2)].ParentId);
        Assert.Null(doc.Devices[D(Ecu)].IoAssignments[new("X1", "1")].LoadDeviceId);
        Assert.Empty(doc.Networks[Net(1)].Members);
        Assert.Empty(doc.Networks[Net(1)].Terminations);
        AssertValid(doc);
        Build().Fails(new DeleteDevice(D(99)), "DEVICE_NOT_FOUND");
    }
}
