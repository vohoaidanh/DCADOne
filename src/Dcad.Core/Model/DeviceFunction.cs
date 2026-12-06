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
}

/// <summary>ADR 0023 §3: a part a device is made of, with how many of it (a relay, its socket, two diodes).</summary>
public sealed record DevicePart(PartId PartId, int Quantity = 1);
