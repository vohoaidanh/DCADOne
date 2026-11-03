// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>A connection point of a library symbol, named by the symbol itself (not by any part).</summary>
public sealed record LibrarySymbolPin(string Id, Point2 Position, Direction Outward);
