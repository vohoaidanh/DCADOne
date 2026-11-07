// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>An axis-aligned ellipse. Coordinates and radii in millimetres (CORE-B4).</summary>
public sealed record EllipsePrimitive(Point2 Center, double RadiusX, double RadiusY) : Primitive;

