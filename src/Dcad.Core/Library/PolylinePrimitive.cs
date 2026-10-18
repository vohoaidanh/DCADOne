// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A polyline or polygon. Coordinates in millimetres, symbol-local.</summary>
public sealed record PolylinePrimitive(ValueList<Point2> Points, bool Closed) : Primitive;
