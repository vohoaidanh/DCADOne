// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §3: one tagged thing in the project (relay K3, ECU A10…) - its functions, the parts it is made of (none, one or
/// several; the first is the main part) and its own values.
/// </summary>
public sealed record Device
{
    public required DeviceId Id { get; init; }

    public required string Tag { get; init; }

    /// <summary>The parts the device is made of, the main part first; empty = no part yet. Read through <see cref="DeviceParts"/>.</summary>
    public ValueList<DevicePart> Parts { get; init; } = [];

    /// <summary>The device's functions by id; made from the main part's function templates when it has a part.</summary>
    public ValueDictionary<string, DeviceFunction> Functions { get; init; } = ValueDictionary<string, DeviceFunction>.Empty;

    /// <summary>The device's own technical values by property id (a fuse's 20 A), over its part's.</summary>
    public ValueDictionary<string, string> Values { get; init; } = ValueDictionary<string, string>.Empty;

    public string Description { get; init; } = string.Empty;

    /// <summary>Code from the project's location list.</summary>
    public string? Location { get; init; }

    public DeviceId? ParentId { get; init; }

    /// <summary>CR-54: what wires land on, said by the engineer for a device with no part; null = as its functions' type says
    /// (<see cref="DeviceParts.ConnectionOf"/>). A part's ports say it themselves, so this waits while the device has one.</summary>
    public PortKind? Connection { get; init; }

    public string? VariantExpr { get; init; }

    public ValueDictionary<LocalPinRef, string> PinNotes { get; init; } = ValueDictionary<LocalPinRef, string>.Empty;

    /// <summary>Harness-side connectors keyed by port id (created automatically for every port).</summary>
    public ValueDictionary<string, HarnessConnector> HarnessConnectors { get; init; } = ValueDictionary<string, HarnessConnector>.Empty;

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
