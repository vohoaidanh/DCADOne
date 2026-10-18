// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>A wire drawing that continues on another sheet (cross-reference text is generated).</summary>
public sealed record OffSheetAnchor(Point2 Position, Direction Direction) : GraphicAnchor;
