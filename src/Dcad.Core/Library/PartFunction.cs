// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// ADR 0023 §2: one function a part has (EPLAN's function template) - what it means (its <see cref="Type"/>), which of the
/// part's pins each of the type's points is, and the symbol that draws it.
/// </summary>
public sealed record PartFunction
{
    /// <summary>The function's id within the part (<c>coil</c>, <c>contact</c>); a placed symbol names it until step P5.</summary>
    public required string Id { get; init; }

    public required FunctionTypeId Type { get; init; }

    /// <summary>The type's point name (the symbol's pin id) to the part's pin; an optional point of the type may be left out.</summary>
    public ValueDictionary<string, LocalPinRef> Points { get; init; } = ValueDictionary<string, LocalPinRef>.Empty;

    /// <summary>
    /// ADR 0023 §8: the piece's values, by its block's fields (<c>coilVoltage</c> → <c>12</c>; numbers in their base unit,
    /// CR-19). Read through <see cref="PartAttributes"/>-style funnels, never directly.
    /// </summary>
    public ValueDictionary<string, string> Values { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>The symbol that draws the function (ADR 0023 §2: optional from step P7, the type's first symbol then).</summary>
    public required SymbolRef Symbol { get; init; }
}
