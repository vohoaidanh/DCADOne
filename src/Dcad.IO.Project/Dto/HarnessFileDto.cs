// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Dto;

/// <summary><c>harnesses/&lt;harness-id&gt;.json</c>: a harness and its topology; nodes and segments sorted by id.</summary>
internal sealed class HarnessFileDto : FileDto
{
    public required Guid Id { get; set; }

    public required string Tag { get; set; }

    public string? Name { get; set; }

    public string? PartNumber { get; set; }

    public string? Variant { get; set; }

    public required TopologyDto Topology { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class TopologyDto
{
    public required Guid Id { get; set; }

    public List<NodeDto>? Nodes { get; set; }

    public List<SegmentDto>? Segments { get; set; }
}

internal sealed class NodeDto
{
    public required Guid Id { get; set; }

    public string? Name { get; set; }

    public required NodeKind Kind { get; set; }

    public required PointDto Position { get; set; }

    public PartId? Part { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class SegmentDto
{
    public required Guid Id { get; set; }

    public required Guid NodeA { get; set; }

    public required Guid NodeB { get; set; }

    public required double LengthMm { get; set; }

    public double? ToleranceMm { get; set; }

    public List<ProtectionDto>? Protections { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class ProtectionDto
{
    public required ProtectionKind Kind { get; set; }

    public PartId? Part { get; set; }

    public string? Coverage { get; set; }

    public double? StartOffsetMm { get; set; }

    public double? EndOffsetMm { get; set; }
}
