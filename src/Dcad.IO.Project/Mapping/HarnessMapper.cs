// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary><c>harnesses/&lt;id&gt;.json</c> ↔ a harness and its own topology (one topology per harness in v1).</summary>
internal static class HarnessMapper
{
    public static HarnessFileDto ToDto(Harness h, Topology t) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Id = h.Id.Value,
        Tag = h.Tag,
        Name = Map.Text(h.Name),
        PartNumber = h.PartNumber,
        Variant = h.VariantExpr,
        Topology = new TopologyDto
        {
            Id = t.Id.Value,
            Nodes = Map.List(t.Nodes.Values, n => new NodeDto
            {
                Id = n.Id.Value,
                Name = Map.Text(n.Name),
                Kind = n.Kind,
                Position = Map.Point(n.Position),
                Part = n.PartId,
                Ext = Map.Ext(n.Ext),
            }),
            Segments = Map.List(t.Segments.Values, s => new SegmentDto
            {
                Id = s.Id.Value,
                NodeA = s.NodeA.Value,
                NodeB = s.NodeB.Value,
                LengthMm = s.LengthMm,
                ToleranceMm = s.ToleranceMm,
                Protections = Map.List(s.Protections, p => new ProtectionDto
                {
                    Kind = p.Kind,
                    Part = p.PartId,
                    Coverage = p.Coverage,
                    StartOffsetMm = p.StartOffsetMm,
                    EndOffsetMm = p.EndOffsetMm,
                }),
                Ext = Map.Ext(s.Ext),
            }),
        },
        Ext = Map.Ext(h.Ext),
    };

    public static (Harness Harness, Topology Topology) FromDto(HarnessFileDto h)
    {
        var topology = new Topology
        {
            Id = new TopologyId(h.Topology.Id),
            Nodes = Map.Index(
                (h.Topology.Nodes ?? []).Select(n => new TopologyNode
                {
                    Id = new NodeId(n.Id),
                    Name = n.Name ?? string.Empty,
                    Kind = n.Kind,
                    Position = Map.Point(n.Position),
                    PartId = n.Part,
                    Ext = Map.Ext(n.Ext),
                }),
                n => n.Id,
                "node id"),
            Segments = Map.Index(
                (h.Topology.Segments ?? []).Select(s => new Segment
                {
                    Id = new SegmentId(s.Id),
                    NodeA = new NodeId(s.NodeA),
                    NodeB = new NodeId(s.NodeB),
                    LengthMm = s.LengthMm,
                    ToleranceMm = s.ToleranceMm,
                    Protections = Map.List(s.Protections, p => new Protection(p.Kind)
                    {
                        PartId = p.Part,
                        Coverage = p.Coverage,
                        StartOffsetMm = p.StartOffsetMm,
                        EndOffsetMm = p.EndOffsetMm,
                    }),
                    Ext = Map.Ext(s.Ext),
                }),
                s => s.Id,
                "segment id"),
        };
        var harness = new Harness
        {
            Id = new HarnessId(h.Id),
            Tag = h.Tag,
            Name = h.Name ?? string.Empty,
            PartNumber = h.PartNumber,
            TopologyId = topology.Id,
            VariantExpr = h.Variant,
            Ext = Map.Ext(h.Ext),
        };
        return (harness, topology);
    }
}
