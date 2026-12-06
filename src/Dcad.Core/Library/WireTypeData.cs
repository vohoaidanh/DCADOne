// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Data of a part with category <see cref="ProductGroupId.WireType"/>.</summary>
public sealed record WireTypeData
{
    public required double CsaMm2 { get; init; }

    public int? Awg { get; init; }

    public required double OuterDiaMm { get; init; }

    /// <summary>E.g. <c>ISO6722</c>, <c>SAE_J1128</c>.</summary>
    public string Standard { get; init; } = string.Empty;

    /// <summary>E.g. <c>FLRY-B</c>, <c>TXL</c>.</summary>
    public string Designation { get; init; } = string.Empty;

    public string? TempClass { get; init; }
}
