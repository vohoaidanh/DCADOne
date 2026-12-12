// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>A pin of a port.</summary>
public sealed record PinDef
{
    public required string Id { get; init; }

    /// <summary>Function name, e.g. <c>INJ1</c>, <c>KL30</c>.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>What the pin carries (ADR 0023 §2: was <c>function</c>).</summary>
    public PinRole Role { get; init; }

    public PinDirection Direction { get; init; }

    public double? MaxCurrentA { get; init; }

    /// <summary>Default cross-section for new wires on this pin.</summary>
    public double? RecommendedCsaMm2 { get; init; }

    public IoChannel? Io { get; init; }
}
