// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// ADR 0023 §2: one function a part has (EPLAN's function template) - what it means (its <see cref="Type"/>, a function
/// block), which of the part's pins each of the block's points is, its values and, optionally, the symbol that draws it.
/// Read a part's functions through <see cref="PartFunctions.Of"/>, which adds the one-block rule.
/// </summary>
public sealed record PartFunction
{
    /// <summary>The function's id within the part (<c>coil</c>, <c>contact</c>); a placed symbol names it until step P5.</summary>
    public required string Id { get; init; }

    public required FunctionTypeId Type { get; init; }

    /// <summary>The maker's name of the piece or channel (<c>OUT_LS_02</c>); empty = none.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The type's point name (the symbol's pin id) to the part's pin; an optional point of the type may be left out.</summary>
    public ValueDictionary<string, LocalPinRef> Points { get; init; } = ValueDictionary<string, LocalPinRef>.Empty;

    /// <summary>
    /// ADR 0023 §8: the piece's values, by its block's fields (<c>coilVoltage</c> → <c>12</c>; numbers in their base unit,
    /// CR-19). Read through <see cref="PartAttributes"/>-style funnels, never directly.
    /// </summary>
    public ValueDictionary<string, string> Values { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>
    /// ADR 0023 §2: other blocks the piece may be configured as (an ECU channel that is a PWM output or a digital input); each
    /// has the same points as <see cref="Type"/> (<c>PART_FUNCTION_ALTERNATIVE_POINTS</c>).
    /// </summary>
    public ValueList<FunctionTypeId> Alternatives { get; init; } = [];

    /// <summary>
    /// The symbol that draws the function (an ECU's own symbol); null = the first symbol of its block (ADR 0023 §2,
    /// <see cref="Model.SymbolResolver"/>).
    /// </summary>
    public SymbolRef? Symbol { get; init; }
}
