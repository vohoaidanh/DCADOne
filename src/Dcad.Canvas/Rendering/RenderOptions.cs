// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Canvas.Rendering;

/// <summary>The style and level-of-detail thresholds for <see cref="Renderer"/>. See docs/03-architecture.md section 4.</summary>
public sealed record RenderOptions
{
    /// <summary>The screen, light theme.</summary>
    public static RenderOptions Default { get; } = new();

    /// <summary>The screen, dark theme.</summary>
    public static RenderOptions Dark { get; } = new() { Style = DrawingStyle.Dark };

    /// <summary>Paper: true line widths, however thin, in the light style, and every detail: a page can be enlarged, so
    /// nothing is left out for its size.</summary>
    public static RenderOptions Print { get; } = new() { MinStrokePixels = 0f, PinMarkerRadius = 0f, ShowFreePinMarkers = false, MinTextPixelHeight = 0f, MinSymbolDetailPixelHeight = 0f, MinPinMarkerZoom = 0 };

    public DrawingStyle Style { get; init; } = DrawingStyle.Light;

    /// <summary>The step of the grid to draw on the paper (CV-04), or null for none; never set for print.</summary>
    public double? GridStepMm { get; init; }

    /// <summary>ST-04 *Grid style*: lines instead of dots.</summary>
    public bool GridLines { get; init; }

    /// <summary>The thinnest line on screen (VS-03): widths are true to scale above it.</summary>
    public float MinStrokePixels { get; init; } = 1f;

    /// <summary>Text below this screen height (px) is skipped entirely.</summary>
    public float MinTextPixelHeight { get; init; } = 4f;

    /// <summary>Symbols whose screen bounds are below this height (px) are drawn as their outline box (VS-10).</summary>
    public float MinSymbolDetailPixelHeight { get; init; } = 6f;

    public float PinMarkerRadius { get; init; } = 1f;

    /// <summary>A free pin's marker helps while drawing; it is not part of the printed drawing (docs/ui/PLAN.md, U3.2 slice g).</summary>
    public bool ShowFreePinMarkers { get; init; } = true;

    /// <summary>D-94: a drawing with no paper (the component editor) is drawn on paper everywhere - the paper colour as the
    /// background, a faint line every five grid steps and a cross at the origin - instead of the grey outside a page.</summary>
    public bool Board { get; init; }

    /// <summary>Below this zoom (px per mm) pin markers are not drawn: at the usual 5 mm spacing they would crowd each other (CV-08).</summary>
    public double MinPinMarkerZoom { get; init; } = 1;

    /// <summary>RP-01: the title block's fixed texts; null = the project's print language (<c>PrintSettings.Language</c>),
    /// so the screen and the paper read the same.</summary>
    public TitleBlockCaptions? Captions { get; init; }

    /// <summary>CR-36 e: the texts of a plot frame as they are written (<c>{Project.Name}</c>) instead of their values; the frame editors only.</summary>
    public bool ShowExpressions { get; init; }

    /// <summary>RP-01 *Black and white*: no colour anywhere - wires are drawn in the line colour whatever their own
    /// (their colour code text still says it), a sheet graphic's own colours become black lines and grey fills. Use with
    /// <see cref="DrawingStyle.Monochrome"/>.</summary>
    public bool Monochrome { get; init; }
}
