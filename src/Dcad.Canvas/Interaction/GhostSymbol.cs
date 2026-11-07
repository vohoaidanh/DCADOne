// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Canvas.Interaction;

/// <summary>What the place tool holds under the pointer (SY-17, VS-07).</summary>
public sealed record GhostSymbol(SymbolDef Symbol, Point2 Position, Rotation Rotation, bool Mirrored);

/// <summary>A move before it is released (SE-03): where the symbols would land, the wires as they would run, and an outline of anything else.</summary>
public sealed record MoveGhost(IReadOnlyList<GhostSymbol> Symbols, IReadOnlyList<IReadOnlyList<Point2>> Wires, IReadOnlyList<Rect2> Boxes);

/// <summary>What a text or label tool holds under the pointer as preview.</summary>
public sealed record GhostText(string Text, Point2 Position, double HeightMm, Rotation Rotation = Rotation.R0);
