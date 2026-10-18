// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A physical interface of a part (usually a connector of the device).</summary>
public sealed record PortDef
{
    public required string Id { get; init; }

    public PortKind Kind { get; init; }

    public ValueList<PinDef> Pins { get; init; } = [];

    /// <summary>
    /// Dynamic ports have no declared pins; a device chooses the count and pins are named <c>1..N</c>
    /// (splices, ground points, inline connectors).
    /// </summary>
    public bool IsDynamic { get; init; }

    /// <summary>Harness-side housings that mate with this port.</summary>
    public ValueList<PartId> MatingPartIds { get; init; } = [];
}
