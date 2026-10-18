// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// The harness side of one device port (the plug mating with the device's header, a ring terminal on a
/// stud, or one half of an inline connector). Identified by its device and <see cref="PortId"/>.
/// </summary>
public sealed record HarnessConnector
{
    public required string PortId { get; init; }

    /// <summary>Display tag, default <c>{DeviceTag}.{PortId}</c>.</summary>
    public required string Tag { get; init; }

    public PartId? HousingPartId { get; init; }

    public HarnessId? HarnessId { get; init; }

    /// <summary>Position on the topology of <see cref="HarnessId"/>.</summary>
    public NodeId? NodeId { get; init; }

    /// <summary>Pin id to cavity / terminal / seal.</summary>
    public ValueDictionary<string, CavityAssignment> Cavities { get; init; } = ValueDictionary<string, CavityAssignment>.Empty;

    /// <summary>Plugin extension data keyed by <c>pluginId.type</c>, values are compact JSON (ADR 0013).</summary>
    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;

    public static string DefaultTag(string deviceTag, string portId) => $"{deviceTag}.{portId}";
}
