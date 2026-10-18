// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A physical wire between two pins. Its drawings are separate <see cref="WireGraphic"/>s.</summary>
public sealed record Wire
{
    public required WireId Id { get; init; }

    public required string Number { get; init; }

    public bool NumberLocked { get; init; }

    public required PinRef A { get; init; }

    public required PinRef B { get; init; }

    public required double CsaMm2 { get; init; }

    /// <summary>Color code(s) from the project color table, e.g. <c>RD</c> or <c>YE/GN</c>.</summary>
    public required string Color { get; init; }

    public PartId? WireTypePartId { get; init; }

    public string? SignalName { get; init; }

    /// <summary>Manual harness override; otherwise resolved from connectors and locations.</summary>
    public HarnessId? HarnessId { get; init; }

    public string? TwistGroup { get; init; }

    public string? ShieldGroup { get; init; }

    public CableId? CableId { get; init; }

    public string? CoreId { get; init; }

    public ValueList<SegmentId> RouteViaSegments { get; init; } = [];

    public double? LengthOverrideMm { get; init; }

    public string? MarkerText { get; init; }

    public string? VariantExpr { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;

    public PinRef End(WireEnd end) => end == WireEnd.A ? A : B;

    public bool Touches(DeviceId device) => A.Device == device || B.Device == device;
}
