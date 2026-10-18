// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A device: an instance of a library part in this project (relay K3, ECU A10...).</summary>
public sealed record Device
{
    public required DeviceId Id { get; init; }

    public required string Tag { get; init; }

    public required PartId PartId { get; init; }

    public string Description { get; init; } = string.Empty;

    /// <summary>Code from the project's location list.</summary>
    public string? Location { get; init; }

    public DeviceId? ParentId { get; init; }

    public string? VariantExpr { get; init; }

    public ValueDictionary<LocalPinRef, string> PinNotes { get; init; } = ValueDictionary<LocalPinRef, string>.Empty;

    /// <summary>Harness-side connectors keyed by port id (created automatically for every port).</summary>
    public ValueDictionary<string, HarnessConnector> HarnessConnectors { get; init; } = ValueDictionary<string, HarnessConnector>.Empty;

    /// <summary>Pin count of the part's dynamic ports (splice, ground point, inline connector).</summary>
    public int DynamicPinCount { get; init; }

    public ValueDictionary<LocalPinRef, IoAssignment> IoAssignments { get; init; } = ValueDictionary<LocalPinRef, IoAssignment>.Empty;

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
