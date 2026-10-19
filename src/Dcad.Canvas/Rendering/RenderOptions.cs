// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Canvas.Rendering;

/// <summary>Level-of-detail thresholds and style for <see cref="Renderer"/>. See docs/03-architecture.md section 4.</summary>
public sealed record RenderOptions
{
    public static RenderOptions Default { get; } = new();

    /// <summary>Text below this screen height (px) is skipped entirely.</summary>
    public float MinTextPixelHeight { get; init; } = 4f;

    /// <summary>Symbols whose screen bounds are below this height (px) are drawn as a filled box, not full detail.</summary>
    public float MinSymbolDetailPixelHeight { get; init; } = 8f;

    public float WireStrokeWidth { get; init; } = 1f;

    public float SymbolStrokeWidth { get; init; } = 1f;

    public float PinMarkerRadius { get; init; } = 1.5f;

    public float FrameStrokeWidth { get; init; } = 1.5f;

    public float ZoneGridStrokeWidth { get; init; } = 0.5f;
}
