// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Selection;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>CORE-E1: the selection is a set of entity references; the typed sets are views of it.</summary>
public sealed class SelectionSetTests
{
    private const string RailKind = "ext:dcad.panel/rail";

    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void TheTypedSets_AreViewsOfTheItems()
    {
        var device = DeviceId.New();
        var wire = WireId.New();
        var symbol = SymbolInstanceId.New();
        var sheet = SheetId.New();
        var label = EntityRef.Of(SignalLabelId.New());

        var set = SelectionSet.Of([device], [wire], [symbol], sheet, [label]);

        Assert.Equal(5, set.Items.Count);
        Assert.Equal([device], set.Devices);
        Assert.Equal([wire], set.Wires);
        Assert.Equal([symbol], set.Symbols);
        Assert.Equal(sheet, set.Sheet);
        Assert.Contains(label, set.Items);
        Assert.False(set.IsEmpty);
        Assert.True(set.SameAs(new SelectionSet(set.Items)));
        Assert.True(SelectionSet.Empty.IsEmpty);
    }

    [Fact]
    public void AnUnknownKind_IsDropped_AndAPluginAnswersForItsOwn()
    {
        var kept = new EntityRef(RailKind, Guid.NewGuid());
        var gone = new EntityRef(RailKind, Guid.NewGuid());
        var unknown = new EntityRef("ext:other/thing", Guid.NewGuid());
        var document = ProjectDocument.Create("Test", Now);
        var set = new SelectionSet([kept, gone, unknown]);

        var pruned = set.Prune(document, kind => kind == RailKind ? new Rails(kept) : null);

        Assert.Equal([kept], pruned.Items);
        Assert.True(set.Prune(document).IsEmpty);
    }

    [Fact]
    public void APluginThatThrows_LosesItsEntity_NotThePrune()
    {
        var rail = new EntityRef(RailKind, Guid.NewGuid());
        var set = new SelectionSet([rail]);

        var pruned = set.Prune(ProjectDocument.Create("Test", Now), _ => new Rails(rail) { Throws = true });

        Assert.True(pruned.IsEmpty);
    }

    [Fact]
    public void WhatADocumentLacks_IsDropped()
    {
        var document = ProjectDocument.Create("Test", Now);
        var set = new SelectionSet(
        [
            EntityRef.Of(DeviceId.New()), EntityRef.Of(WireId.New()), EntityRef.Of(SheetId.New()), EntityRef.Of(SymbolInstanceId.New()),
            EntityRef.Of(SignalLabelId.New()), EntityRef.Of(TextNoteId.New()), EntityRef.Of(WireGraphicId.New()),
        ]);

        Assert.True(set.Prune(document).IsEmpty);
    }

    [Fact]
    public void HarnessEntities_AreKeptWhileTheDocumentHasThem()
    {
        var node = NodeId.New();
        var nodeB = NodeId.New();
        var segment = SegmentId.New();
        var device = DeviceId.New();
        var topology = new Topology
        {
            Id = TopologyId.New(),
            Nodes = ValueDictionary<NodeId, TopologyNode>.Empty
                .SetItem(node, new TopologyNode { Id = node })
                .SetItem(nodeB, new TopologyNode { Id = nodeB }),
            Segments = ValueDictionary<SegmentId, Segment>.Empty
                .SetItem(segment, new Segment { Id = segment, NodeA = node, NodeB = nodeB, LengthMm = 100 }),
        };
        var connector = new HarnessConnector { PortId = "X1", Tag = "K1.X1" };
        var document = ProjectDocument.Create("Test", Now) with
        {
            Topologies = ValueDictionary<TopologyId, Topology>.Empty.SetItem(topology.Id, topology),
            Devices = ValueDictionary<DeviceId, Device>.Empty.SetItem(device, new Device
            {
                Id = device,
                Tag = "K1",
                Parts = DeviceParts.Only(PartId.Parse("dcad/generic-device")),
                HarnessConnectors = ValueDictionary<string, HarnessConnector>.Empty.SetItem("X1", connector),
            }),
        };
        EntityRef[] kept =
        [
            new(EntityKind.Node, node.Value),
            new(EntityKind.Segment, segment.Value),
            new(EntityKind.HarnessConnector, device.Value, "X1"),
            new(EntityKind.Cavity, device.Value, "X1/2"),
        ];
        EntityRef[] gone =
        [
            new(EntityKind.Node, Guid.NewGuid()),
            new(EntityKind.Segment, Guid.NewGuid()),
            new(EntityKind.HarnessConnector, device.Value, "X9"),
            new(EntityKind.HarnessConnector, device.Value),
            new(EntityKind.Cavity, device.Value, "X9/2"),
            new(EntityKind.Cavity, Guid.NewGuid(), "X1/2"),
        ];

        var pruned = new SelectionSet([.. kept, .. gone]).Prune(document);

        Assert.Equal(kept.ToHashSet(), pruned.Items);
    }

    private sealed class Rails(EntityRef existing) : IEntityKindContribution
    {
        public bool Throws { get; init; }

        public string Kind => RailKind;

        public string Title => "Rail";

        public IReadOnlyList<string> ContextCommands => [];

        public IReadOnlyList<string> Find(ProjectDocument document) => [];

        public string DisplayName(ProjectDocument document, string id) => id;

        public bool Exists(ProjectDocument document, string id) =>
            Throws ? throw new InvalidOperationException("broken plugin") : id == existing.Id.ToString("D");

        public object? CreateProperties(IUiHost host, IReadOnlyList<string> ids) => null;
    }
}
