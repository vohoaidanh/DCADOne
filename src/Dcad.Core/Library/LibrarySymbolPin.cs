// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>A connection point of a library symbol, named by the symbol itself (not by any part).</summary>
/// <summary>
/// A connection point of a library symbol. Its id names a function (DIN 72552 where one exists: B+, D+, 30, 87); an
/// optional pin need not be mapped by a part, and is then not drawn (ADR 0020 §6, MD-12). Pins never move.
/// </summary>
/// <param name="IoKind">ADR 0021 §4: the channel kind the pin takes when the symbol is bound; null = any pin.</param>
public sealed record LibrarySymbolPin(string Id, Point2 Position, Direction Outward, bool Optional = false, IoKind? IoKind = null);
