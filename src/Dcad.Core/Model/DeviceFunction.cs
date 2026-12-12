// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §3: one piece of a device - what it means (its function <see cref="Type"/>) and which of the device's pins each of
/// the type's points is. Stored on the device, keyed by an id unique within it; a placed symbol draws one.
/// </summary>
public sealed record DeviceFunction
{
    public required FunctionTypeId Type { get; init; }

    /// <summary>The type's point name to the device's pin; an optional point of the type may be absent.</summary>
    public ValueDictionary<string, LocalPinRef> Points { get; init; } = ValueDictionary<string, LocalPinRef>.Empty;

    /// <summary>The id of the main part's function this is (its template); null for a device with no part.</summary>
    public string? PartFunction { get; init; }

    /// <summary>
    /// ADR 0023 §8: the piece's own values by its block's fields (a fuse's <c>rating</c>), numbers in their base unit (CR-19);
    /// with a part they override the part function's values.
    /// </summary>
    public ValueDictionary<string, string> Values { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>The signal the piece carries (an ECU channel's <c>HORN</c>); empty = none.</summary>
    public string Signal { get; init; } = string.Empty;

    /// <summary>The device the piece drives (an ECU output's load); null = none.</summary>
    public DeviceId? Load { get; init; }

    public string Notes { get; init; } = string.Empty;

    /// <summary>The project gave the piece something of its own (values, a signal, a load or notes): data a part change or a
    /// pin that goes must not drop silently.</summary>
    public bool HasOwnData => Values.Count > 0 || Signal.Length > 0 || Load is not null || Notes.Length > 0;
}

/// <summary>ADR 0023 §3: a part a device is made of, with how many of it (a relay, its socket, two diodes).</summary>
public sealed record DevicePart(PartId PartId, int Quantity = 1);
