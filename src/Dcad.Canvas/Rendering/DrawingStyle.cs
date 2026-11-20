// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// The one style table behind the screen, the PDF and the symbol library (docs/ui VS-01, VS-04, VS-06, VS-08): colours per
/// theme, line widths in millimetres. Print always uses <see cref="Light"/>.
/// </summary>
public sealed record DrawingStyle
{
    public static DrawingStyle Light { get; } = new()
    {
        Outside = new SKColor(0xD4, 0xD7, 0xDC),
        Paper = SKColors.White,
        Frame = SKColors.Black,
        ZoneLine = SKColors.Black,
        SymbolBody = SKColors.Black,
        Wire = new SKColor(0x1F, 0x3A, 0x93),
        Selection = new SKColor(0x00, 0x78, 0xD4),
        Hover = new SKColor(0x00, 0x78, 0xD4, 0x66),
        Crossing = new SKColor(0x10, 0x7C, 0x10),
        UnconnectedPin = new SKColor(0xD1, 0x34, 0x38),
        GridDot = new SKColor(0xC8, 0xC8, 0xC8),
        GridMajorDot = new SKColor(0x96, 0x96, 0x96),
        Text = SKColors.Black,
        Snap = SKColors.OrangeRed,
        Error = new SKColor(0xD1, 0x34, 0x38),
    };

    /// <summary>RP-01 *Black and white*: the light style with every colour black (the paper stays white).</summary>
    public static DrawingStyle Monochrome { get; } = Light with
    {
        Wire = SKColors.Black,
        Crossing = SKColors.Black,
        UnconnectedPin = SKColors.Black,
        Error = SKColors.Black,
        Caption = SKColors.Black,
        Selection = SKColors.Black,
        Hover = SKColors.Black.WithAlpha(0x66),
        Snap = SKColors.Black,
    };

    public static DrawingStyle Dark { get; } = new()
    {
        Outside = new SKColor(0x12, 0x12, 0x12),
        Paper = new SKColor(0x1E, 0x1E, 0x1E),
        Frame = new SKColor(0xD0, 0xD0, 0xD0),
        ZoneLine = new SKColor(0xA0, 0xA0, 0xA0),
        SymbolBody = new SKColor(0xE6, 0xE6, 0xE6),
        Wire = new SKColor(0x7F, 0xA7, 0xFF),
        Selection = new SKColor(0x4C, 0xC2, 0xFF),
        Hover = new SKColor(0x4C, 0xC2, 0xFF, 0x66),
        Crossing = new SKColor(0x4C, 0xC3, 0x8A),
        UnconnectedPin = new SKColor(0xFF, 0x6B, 0x6B),
        Error = new SKColor(0xFF, 0x6B, 0x6B),
        GridDot = new SKColor(0x3A, 0x3A, 0x3A),
        GridMajorDot = new SKColor(0x5E, 0x5E, 0x5E),
        Text = new SKColor(0xE6, 0xE6, 0xE6),
        Snap = new SKColor(0xFF, 0x8C, 0x5A),
    };

    /// <summary>Around the paper (TB-14).</summary>
    public required SKColor Outside { get; init; }

    public required SKColor Paper { get; init; }

    public required SKColor Frame { get; init; }

    /// <summary>Zone dividers and title block lines.</summary>
    public required SKColor ZoneLine { get; init; }

    /// <summary>Symbol bodies, pin stubs and off-sheet arrows.</summary>
    public required SKColor SymbolBody { get; init; }

    public required SKColor Wire { get; init; }

    /// <summary>The selection halo, and the window selection rectangle.</summary>
    public required SKColor Selection { get; init; }

    public required SKColor Hover { get; init; }

    /// <summary>The crossing selection rectangle (VS-06).</summary>
    public required SKColor Crossing { get; init; }

    public required SKColor UnconnectedPin { get; init; }

    public required SKColor GridDot { get; init; }

    /// <summary>Every tenth step of the grid, slightly stronger (CV-04).</summary>
    public required SKColor GridMajorDot { get; init; }

    public required SKColor Text { get; init; }

    public required SKColor Snap { get; init; }

    public SKColor Error { get; init; } = new SKColor(0xD1, 0x34, 0x38);

    /// <summary>The small captions of the title block's cells.</summary>
    public SKColor Caption { get; init; } = new SKColor(0x7F, 0x8C, 0x8D);

    public double FrameWidthMm { get; init; } = 0.5;

    public double ZoneLineWidthMm { get; init; } = 0.25;

    public double SymbolWidthMm { get; init; } = 0.35;

    public double WireWidthMm { get; init; } = 0.35;

    /// <summary>What a selected item's line gains (VS-01); at least <see cref="MinHaloPixels"/> on screen (VS-03).</summary>
    public double SelectionHaloMm { get; init; } = 0.3;

    /// <summary>What the item under the pointer gains (VS-01).</summary>
    public double HoverHaloMm { get; init; } = 0.2;

    /// <summary>The smallest selection halo, in screen pixels: an adorner stays visible when zoomed out.</summary>
    public float MinHaloPixels { get; init; } = 2f;

    /// <summary>Text sizes do not change with the theme; the scene lays out with them (VS-04).</summary>
    public const double CrossReferenceHeightMm = 2.0;

    /// <inheritdoc cref="CrossReferenceHeightMm"/>
    public const double NoteHeightMm = 2.5;

    public const double TagHeightMm = 3.0;

    public const double SecondLineHeightMm = 2.5;

    public const double PinNumberHeightMm = 2.0;

    /// <summary>A pin's name inside a box (CR-19: a text of the placed symbol, as the generator sized it).</summary>
    public const double PinNameHeightMm = 2.0;

    /// <summary>CR-21: the built-in height of a kind of symbol text (<see cref="Dcad.Core.Model.TextField.Kinds"/>) - what a
    /// text takes when no style gives it one. The one place it is decided.</summary>
    public static double HeightOf(string kind) => kind switch
    {
        Dcad.Core.Model.TextField.KindTag => TagHeightMm,
        Dcad.Core.Model.TextField.KindPinNumber => PinNumberHeightMm,
        Dcad.Core.Model.TextField.KindPinName => PinNameHeightMm,
        _ => SecondLineHeightMm,
    };

    /// <summary>A wire's number and specification (WR-16).</summary>
    public const double WireNumberHeightMm = 2.0;

    /// <summary>The open circle of a free pin (SY-03).</summary>
    public const double UnconnectedPinDiameterMm = 1;

    public const double UnconnectedPinWidthMm = 0.25;

    /// <summary>The ring on the pin under the pointer (SY-03).</summary>
    public const double HoverPinDiameterMm = 2;

    public const float MinHoverPinPixels = 4;

    /// <summary>The fill of a selection rectangle, 15 % of its border colour (VS-06).</summary>
    public static SKColor SelectionBoxFill(SKColor border) => border.WithAlpha(0x26);

    /// <summary>The ghost of something being dragged or placed: 50 % of the selection colour (VS-07).</summary>
    public SKColor Ghost => Selection.WithAlpha(0x80);
}
