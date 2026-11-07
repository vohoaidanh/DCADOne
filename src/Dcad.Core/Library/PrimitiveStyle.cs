// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Stroke, fill and dash styles for drawing primitives (CORE-B4).</summary>
public sealed record PrimitiveStyle
{
    /// <summary>Stroke color in 0xRRGGBB format.</summary>
    public uint? Stroke { get; init; }

    /// <summary>Stroke width in millimetres.</summary>
    public double? StrokeWidthMm { get; init; }

    /// <summary>Fill color in 0xRRGGBB format.</summary>
    public uint? Fill { get; init; }

    /// <summary>Dash style of the outline.</summary>
    public DashStyle? Dash { get; init; }
}

