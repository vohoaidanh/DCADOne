// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Where a wire attaches to a symbol, and the outward direction of the pin.</summary>
public sealed record SymbolPinAnchor(LocalPinRef Pin, Point2 Position, Direction Outward);
