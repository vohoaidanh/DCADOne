// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Base of the drawing primitives used by symbols, sheet graphics and housing face drawings.</summary>
public abstract record Primitive
{
    /// <summary>Optional stroke, fill and dash styling (CORE-B4).</summary>
    public PrimitiveStyle? Style { get; init; }

    /// <summary>
    /// In a library symbol, the symbol pin this primitive belongs to (its stub, its label): it is drawn only when the
    /// part maps that pin (ADR 0020 §6). Null = always drawn. Not used outside library symbols.
    /// </summary>
    public string? Pin { get; init; }
}
