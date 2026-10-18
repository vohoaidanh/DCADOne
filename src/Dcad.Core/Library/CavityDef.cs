// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A cavity of a connector housing.</summary>
public sealed record CavityDef
{
    public required string Id { get; init; }

    public ValueList<PartId> CompatibleTerminalIds { get; init; } = [];

    /// <summary>Position on the face drawing (mm), if known.</summary>
    public Point2? Position { get; init; }

    public double? SizeMm { get; init; }
}
