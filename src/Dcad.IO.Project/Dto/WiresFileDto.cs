// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.IO.Project.Dto;

/// <summary><c>wires.json</c>: all wires, sorted by number then id.</summary>
internal sealed class WiresFileDto : FileDto
{
    public required List<WireDto> Wires { get; set; }
}

internal sealed class WireDto
{
    public required Guid Id { get; set; }

    public required string Number { get; set; }

    public bool? NumberLocked { get; set; }

    public required PinRefDto A { get; set; }

    public required PinRefDto B { get; set; }

    public required double CsaMm2 { get; set; }

    public required string Color { get; set; }

    public PartId? WireType { get; set; }

    public string? Signal { get; set; }

    public Guid? Harness { get; set; }

    public string? TwistGroup { get; set; }

    public string? ShieldGroup { get; set; }

    public Guid? Cable { get; set; }

    public string? Core { get; set; }

    public List<Guid>? Route { get; set; }

    public double? LengthOverrideMm { get; set; }

    public string? Marker { get; set; }

    public string? Variant { get; set; }

    public ExtDto? Ext { get; set; }
}
