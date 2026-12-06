// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>Data of a part with category <see cref="ProductGroupId.Cable"/>.</summary>
public sealed record CableData
{
    public ValueList<CableCoreDef> Cores { get; init; } = [];

    public bool Shielded { get; init; }

    public double OuterDiaMm { get; init; }

    /// <summary>Pairs of core ids twisted together (e.g. CAN_H / CAN_L).</summary>
    public ValueList<LocalPinRef> TwistedPairs { get; init; } = [];

    public bool HasCore(string coreId) => Cores.Any(c => c.Id == coreId);
}
