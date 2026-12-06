// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>Data of a part with category <see cref="ProductGroupId.ConnectorHousing"/>.</summary>
public sealed record ConnectorHousingData
{
    public ValueList<CavityDef> Cavities { get; init; } = [];

    public HousingGender Gender { get; init; }

    public bool Sealed { get; init; }

    public ValueList<PartId> MatingHousingIds { get; init; } = [];

    public ValueList<Primitive> FaceOutline { get; init; } = [];

    public FaceViewDirection FaceViewDirection { get; init; }

    /// <summary>Plug for unused cavities of sealed housings.</summary>
    public PartId? CavityPlugPartId { get; init; }
}
