// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>Optional mechanical data for panel / PDU layout (used after v1).</summary>
public sealed record MechanicalData
{
    public double WidthMm { get; init; }

    public double HeightMm { get; init; }

    public double DepthMm { get; init; }

    public MountingKind Mounting { get; init; }

    public ValueList<Primitive> FrontView { get; init; } = [];

    public ValueList<Point2> MountingHoles { get; init; } = [];

    public ValueList<Primitive> Cutout { get; init; } = [];
}
