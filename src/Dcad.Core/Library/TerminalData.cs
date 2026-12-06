// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>Data of a part with category <see cref="ProductGroupId.Terminal"/>.</summary>
public sealed record TerminalData
{
    public TerminalKind Kind { get; init; }

    public double CsaMinMm2 { get; init; }

    public double CsaMaxMm2 { get; init; }

    public double? InsulationDiaMinMm { get; init; }

    public double? InsulationDiaMaxMm { get; init; }

    public double? StripLengthMm { get; init; }

    /// <summary>Stud size for ring/fork terminals, e.g. <c>M6</c>.</summary>
    public string? StudSize { get; init; }

    public ValueList<PartId> CompatibleSealIds { get; init; } = [];
}
