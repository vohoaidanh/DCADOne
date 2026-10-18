// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>The drawing of a wire on one sheet. Endpoints come from the anchors.</summary>
public sealed record WireGraphic
{
    public required WireGraphicId Id { get; init; }

    public required WireId WireId { get; init; }

    public required GraphicAnchor Start { get; init; }

    public required GraphicAnchor End { get; init; }

    public ValueList<Point2> Vertices { get; init; } = [];
}
