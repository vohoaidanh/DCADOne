// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A vehicle network (CAN, CAN FD, LIN, Ethernet), ADR 0015.</summary>
public sealed record BusNetwork
{
    public required NetworkId Id { get; init; }

    public required string Name { get; init; }

    public BusKind Kind { get; init; }

    public int BitrateKbps { get; init; } = 500;

    public int? DataBitrateKbps { get; init; }

    public ValueList<BusMember> Members { get; init; } = [];

    public ValueList<BusTermination> Terminations { get; init; } = [];

    public double? MaxStubLengthMm { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
