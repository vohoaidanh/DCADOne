// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.IO.Project.Dto;

/// <summary><c>devices.json</c>: all devices, sorted by tag then id.</summary>
internal sealed class DevicesFileDto : FileDto
{
    public required List<DeviceDto> Devices { get; set; }
}

internal sealed class DeviceDto
{
    public required Guid Id { get; set; }

    public required string Tag { get; set; }

    /// <summary>ADR 0023 §3: the parts the device is made of, the main part first; absent = no part.</summary>
    public List<DevicePartDto>? Parts { get; set; }

    /// <summary>ADR 0023 §3: the device's functions, sorted by id.</summary>
    public List<DeviceFunctionDto>? Functions { get; set; }

    /// <summary>ADR 0023 §3: the device's own technical values by property id.</summary>
    public SortedDictionary<string, string>? Values { get; set; }

    public string? Description { get; set; }

    public string? Location { get; set; }

    public Guid? Parent { get; set; }

    public string? Variant { get; set; }

    public int? DynamicPins { get; set; }

    public List<PinNoteDto>? PinNotes { get; set; }

    public List<HarnessConnectorDto>? HarnessConnectors { get; set; }

    public List<IoAssignmentDto>? IoAssignments { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class DevicePartDto
{
    public required PartId Part { get; set; }

    /// <summary>Written only when not 1.</summary>
    public int? Quantity { get; set; }
}

internal sealed class DeviceFunctionDto
{
    public required string Id { get; set; }

    public required FunctionTypeId Type { get; set; }

    /// <summary>Sorted by point name.</summary>
    public List<FunctionPointDto>? Points { get; set; }

    /// <summary>The main part's function this is; absent for a device with no part.</summary>
    public string? PartFunction { get; set; }

    public SortedDictionary<string, string>? Values { get; set; }

    public string? Signal { get; set; }

    public Guid? Load { get; set; }

    public string? Notes { get; set; }
}

internal sealed class PinNoteDto
{
    public required string Port { get; set; }

    public required string Pin { get; set; }

    public required string Note { get; set; }
}

internal sealed class HarnessConnectorDto
{
    public required string Port { get; set; }

    public required string Tag { get; set; }

    public PartId? Housing { get; set; }

    public Guid? Harness { get; set; }

    public Guid? Node { get; set; }

    public List<CavityAssignmentDto>? Cavities { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class CavityAssignmentDto
{
    public required string Pin { get; set; }

    public required string Cavity { get; set; }

    public PartId? Terminal { get; set; }

    public PartId? Seal { get; set; }
}

internal sealed class IoAssignmentDto
{
    public required string Port { get; set; }

    public required string Pin { get; set; }

    public string? Signal { get; set; }

    public required IoKind Kind { get; set; }

    public Guid? Load { get; set; }

    public double? LoadCurrentA { get; set; }

    public string? Notes { get; set; }
}
