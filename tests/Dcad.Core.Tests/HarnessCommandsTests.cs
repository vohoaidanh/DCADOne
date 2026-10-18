// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Harnesses;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class HarnessCommandsTests
{
    private static readonly DevicePortRef LampConnector = new(D(Lamp1), "X1");

    [Fact]
    public void AddHarness_CreatesItsTopology()
    {
        var doc = Build();

        Assert.True(doc.Topologies.ContainsKey(Tp(1)));
        doc.Fails(new AddHarness(new Harness { Id = H(2), Tag = "w1", TopologyId = Tp(2) }), "HARNESS_TAG_DUPLICATE");
        doc.Fails(new AddHarness(new Harness { Id = H(2), Tag = "W2", TopologyId = Tp(1) }), "TOPOLOGY_ALREADY_EXISTS");
        doc.Fails(new AddHarness(new Harness { Id = H(1), Tag = "W2", TopologyId = Tp(2) }), "HARNESS_ALREADY_EXISTS");
        doc.Fails(new AddHarness(new Harness { Id = H(2), Tag = "", TopologyId = Tp(2) }), "HARNESS_TAG_EMPTY");
    }

    [Fact]
    public void ConnectorPlacement_RequiresHarnessAndNodeOfItsTopology()
    {
        var doc = Build();
        doc.Fails(new PlaceConnectorOnNode(LampConnector, N(1)), "CONNECTOR_NOT_IN_HARNESS");
        doc.Fails(new AssignConnectorToHarness(LampConnector, H(9)), "DEVICE_CONNECTOR_HARNESS_MISSING");

        doc = doc.Run(new AssignConnectorToHarness(LampConnector, H(1))).Run(new PlaceConnectorOnNode(LampConnector, N(1)));

        Assert.Equal(N(1), doc.Devices[D(Lamp1)].HarnessConnectors["X1"].NodeId);
        doc.Fails(new PlaceConnectorOnNode(LampConnector, N(99)), "DEVICE_CONNECTOR_NODE_MISSING");
        doc.Fails(new PlaceConnectorOnNode(new DevicePortRef(D(Lamp1), "X9"), N(1)), "CONNECTOR_NOT_FOUND");
        doc.Fails(new PlaceConnectorOnNode(new DevicePortRef(D(99), "X1"), N(1)), "DEVICE_NOT_FOUND");

        var same = doc.Run(new AssignConnectorToHarness(LampConnector, H(1)));
        Assert.Equal(N(1), same.Devices[D(Lamp1)].HarnessConnectors["X1"].NodeId);
        var cleared = doc.Run(new AssignConnectorToHarness(LampConnector, null));
        Assert.Null(cleared.Devices[D(Lamp1)].HarnessConnectors["X1"].NodeId);
        doc.Run(new PlaceConnectorOnNode(LampConnector, null));
    }

    [Fact]
    public void Segments_ValidateNodesLengthAndDuplicates()
    {
        var doc = Build().Run(new AddNode(Tp(1), new TopologyNode { Id = N(3) }));
        Segment Seg(int n, int a, int b, double length = 100) => new() { Id = Sg(n), NodeA = N(a), NodeB = N(b), LengthMm = length };

        doc.Run(new AddSegment(Tp(1), Seg(2, 2, 3)));
        doc.Fails(new AddSegment(Tp(1), Seg(2, 1, 9)), "SEGMENT_NODE_MISSING");
        doc.Fails(new AddSegment(Tp(1), Seg(2, 3, 3)), "SEGMENT_SELF_LOOP");
        doc.Fails(new AddSegment(Tp(1), Seg(2, 2, 3, 0)), "SEGMENT_LENGTH_INVALID");
        doc.Fails(new AddSegment(Tp(1), Seg(2, 2, 1)), "SEGMENT_DUPLICATE");
        doc.Fails(new AddSegment(Tp(1), Seg(1, 2, 3)), "SEGMENT_ALREADY_EXISTS");
        doc.Fails(new AddSegment(Tp(1), Seg(2, 2, 3) with { ToleranceMm = -1 }), "SEGMENT_TOLERANCE_INVALID");
        doc.Fails(new AddSegment(Tp(9), Seg(2, 2, 3)), "TOPOLOGY_NOT_FOUND");
        doc.Fails(new AddNode(Tp(1), new TopologyNode { Id = N(3) }), "NODE_ALREADY_EXISTS");

        var resized = doc.Run(new SetSegmentLength(Tp(1), Sg(1), 950));
        Assert.Equal(950, resized.Topologies[Tp(1)].Segments[Sg(1)].LengthMm);
        doc.Fails(new SetSegmentLength(Tp(1), Sg(1), -1), "SEGMENT_LENGTH_INVALID");
        doc.Fails(new SetSegmentLength(Tp(1), Sg(9), 1), "SEGMENT_NOT_FOUND");
        Assert.True(Seg(9, 1, 2).Connects(N(2), N(1)));
    }

    [Fact]
    public void MoveNode_ChangesDrawingOnly()
    {
        var doc = Build().Run(new MoveNode(Tp(1), N(2), new Point2(10, 10)));

        Assert.Equal(new Point2(10, 10), doc.Topologies[Tp(1)].Nodes[N(2)].Position);
        Assert.Equal(800, doc.Topologies[Tp(1)].Segments[Sg(1)].LengthMm);
        doc.Fails(new MoveNode(Tp(1), N(9), Point2.Origin), "NODE_NOT_FOUND");
    }

    [Fact]
    public void DeleteNode_RemovesSegmentsRoutesAndPlacements()
    {
        var doc = Build()
            .Run(new AssignConnectorToHarness(LampConnector, H(1)))
            .Run(new PlaceConnectorOnNode(LampConnector, N(2)));
        doc = doc.Run(new UpdateWire(doc.Wires[W(1)] with { RouteViaSegments = [Sg(1)] }));

        doc = doc.Run(new DeleteNode(Tp(1), N(2)));

        Assert.Empty(doc.Topologies[Tp(1)].Segments);
        Assert.Empty(doc.Wires[W(1)].RouteViaSegments);
        Assert.Null(doc.Devices[D(Lamp1)].HarnessConnectors["X1"].NodeId);
        doc.Fails(new DeleteNode(Tp(1), N(2)), "NODE_NOT_FOUND");
    }

    [Fact]
    public void DeleteSegment_RemovesRoutes()
    {
        var doc = Build();
        doc = doc.Run(new UpdateWire(doc.Wires[W(1)] with { RouteViaSegments = [Sg(1)] }));

        doc = doc.Run(new DeleteSegment(Tp(1), Sg(1)));

        Assert.Empty(doc.Wires[W(1)].RouteViaSegments);
        doc.Fails(new DeleteSegment(Tp(1), Sg(1)), "SEGMENT_NOT_FOUND");
    }

    [Fact]
    public void DeleteHarness_ClearsEveryReference()
    {
        var doc = Build()
            .Run(new AssignConnectorToHarness(LampConnector, H(1)))
            .Run(new PlaceConnectorOnNode(LampConnector, N(1)))
            .Run(new UpdateLocation(new Location("front_L", "Front left") { HarnessId = H(1) }));
        doc = doc.Run(new UpdateWire(doc.Wires[W(1)] with { HarnessId = H(1), RouteViaSegments = [Sg(1)] }));

        doc = doc.Run(new DeleteHarness(H(1)));

        Assert.Empty(doc.Harnesses);
        Assert.Empty(doc.Topologies);
        Assert.Null(doc.Wires[W(1)].HarnessId);
        Assert.Empty(doc.Wires[W(1)].RouteViaSegments);
        Assert.Null(doc.Devices[D(Lamp1)].HarnessConnectors["X1"].HarnessId);
        Assert.Null(doc.Locations["front_L"].HarnessId);
        AssertValid(doc);
        doc.Fails(new DeleteHarness(H(1)), "HARNESS_NOT_FOUND");
    }
}
