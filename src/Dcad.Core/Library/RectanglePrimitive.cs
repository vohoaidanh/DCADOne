// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>An axis-aligned rectangle. Coordinates in millimetres, symbol-local.</summary>
public sealed record RectanglePrimitive(Point2 Corner1, Point2 Corner2) : Primitive;
