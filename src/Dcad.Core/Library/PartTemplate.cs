// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// Marks a <see cref="Part"/> as the starting point for symbol-first drawing (ADR 0019, SF-03). A template names the
/// symbols it is the default part for and, when it asks for a value ("20 A"), which attribute holds it; a part with
/// that value is a derived part (<see cref="PartTemplates.Derive"/>).
/// </summary>
public sealed record PartTemplate
{
    /// <summary>The symbols for which this part is what placing the symbol alone creates.</summary>
    public ValueList<SymbolRef> DefaultFor { get; init; } = [];

    /// <summary>The attribute that holds the value (<c>ratingA</c>, <c>resistance</c>); null = the template takes no value.</summary>
    public string? ValueAttribute { get; init; }

    /// <summary>Unit written after the value ("A", "Ω", "F"); null = a unit-less value.</summary>
    public string? Unit { get; init; }

    /// <summary>Suggested values, in the syntax of <see cref="PartTemplates.TryNormalizeValue"/>.</summary>
    public ValueList<string> Presets { get; init; } = [];

    /// <summary>True: a derived part rates every pin with the value (only for a unit of amperes).</summary>
    public bool PinRating { get; init; }
}
