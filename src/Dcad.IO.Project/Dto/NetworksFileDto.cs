// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.IO.Project.Dto;

/// <summary><c>networks.json</c>: CAN/LIN/Ethernet networks, sorted by name then id.</summary>
internal sealed class NetworksFileDto : FileDto
{
    public required List<NetworkDto> Networks { get; set; }
}

internal sealed class NetworkDto
{
    public required Guid Id { get; set; }

    public required string Name { get; set; }

    public required BusKind Kind { get; set; }

    public int? BitrateKbps { get; set; }

    public int? DataBitrateKbps { get; set; }

    public List<BusMemberDto>? Members { get; set; }

    public List<BusTerminationDto>? Terminations { get; set; }

    public double? MaxStubLengthMm { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class BusMemberDto
{
    public required Guid Device { get; set; }

    public required LocalPinDto High { get; set; }

    public LocalPinDto? Low { get; set; }
}

internal sealed class BusTerminationDto
{
    public Guid? Device { get; set; }

    public required double ResistanceOhm { get; set; }
}
