// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>A circle. Coordinates in millimetres, symbol-local.</summary>
public sealed record CirclePrimitive(Point2 Center, double Radius) : Primitive;
