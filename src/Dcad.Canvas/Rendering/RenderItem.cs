// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>Geometry + style + bounds + owning entity, as produced by <see cref="SceneBuilder"/>. See docs/03-architecture.md section 4.</summary>
public abstract record RenderItem
{
    public required EntityRef Owner { get; init; }

    public required Rect2 Bounds { get; init; }
}

public sealed record LineRenderItem : RenderItem
{
    public required Point2 From { get; init; }

    public required Point2 To { get; init; }
}

public sealed record PolylineRenderItem : RenderItem
{
    public required ValueList<Point2> Points { get; init; }

    public bool Closed { get; init; }
}

public sealed record ArcRenderItem : RenderItem
{
    public required Point2 Center { get; init; }

    public required double Radius { get; init; }

    public required double StartAngleDeg { get; init; }

    public required double SweepAngleDeg { get; init; }
}

public sealed record CircleRenderItem : RenderItem
{
    public required Point2 Center { get; init; }

    public required double Radius { get; init; }
}

public sealed record RectRenderItem : RenderItem
{
    public required Point2 Corner1 { get; init; }

    public required Point2 Corner2 { get; init; }
}

public sealed record TextRenderItem : RenderItem
{
    public required Point2 Position { get; init; }

    public required string Text { get; init; }

    public required double HeightMm { get; init; }

    public Rotation Rotation { get; init; } = Rotation.R0;

    public Dcad.Core.Library.HorizontalAlign HAlign { get; init; } = Dcad.Core.Library.HorizontalAlign.Left;

    public Dcad.Core.Library.VerticalAlign VAlign { get; init; } = Dcad.Core.Library.VerticalAlign.Baseline;

    public bool Bold { get; init; }

    public bool Italic { get; init; }

    public bool Framed { get; init; }
}

public sealed record SheetGraphicRenderItem : RenderItem
{
    public required SheetGraphic Graphic { get; init; }
}

/// <summary>One placed symbol. The renderer draws it via a cached <c>SKPicture</c> keyed by the symbol definition.</summary>
public sealed record SymbolRefRenderItem : RenderItem
{
    public required Dcad.Core.Library.SymbolDef Symbol { get; init; }

    public required Point2 Position { get; init; }

    public required Rotation Rotation { get; init; }

    public required bool Mirrored { get; init; }

    /// <summary>SE-16: the symbol cannot be moved; a padlock shows on it while it is selected or under the pointer (DP-G3).</summary>
    public bool Locked { get; init; }
}

/// <summary>Which text of a placed symbol an item is.</summary>
public enum SymbolTextKind
{
    Tag,

    /// <summary>Any other text of the device or its part (value, description, an attribute…).</summary>
    Property,
    PinNumber,
    PinName,
}

/// <summary>
/// A text that goes with a placed symbol (SY-12…SY-14, CR-19): re-placed with the symbol, upright or turned to 90°, one per
/// shown <see cref="Field"/>.
/// </summary>
public sealed record SymbolTextRenderItem : RenderItem
{
    public required SymbolTextKind Kind { get; init; }

    /// <summary>The text field it draws (<see cref="Dcad.Core.Model.TextField"/>).</summary>
    public string Field { get; init; } = string.Empty;

    /// <summary>Which way it reads on the page (CR-21: any of the four).</summary>
    public Rotation Rotation { get; init; }

    public required Point2 Position { get; init; }

    public required string Text { get; init; }

    public required double HeightMm { get; init; }

    /// <summary>CR-21: its style, resolved (<see cref="Dcad.Core.Model.SymbolTextFields.StyleOf"/>).</summary>
    public bool Bold { get; init; }

    public bool Italic { get; init; }

    /// <summary>0xRRGGBB, or null for the drawing's text colour.</summary>
    public uint? Color { get; init; }

    /// <summary>CR-22: one of <see cref="Dcad.Core.Model.TextFonts"/>, or null for the default.</summary>
    public string? Font { get; init; }

    /// <summary>CR-22: a frame around it.</summary>
    public bool Frame { get; init; }

    /// <summary>CR-22: the paper behind it hides what is drawn under it.</summary>
    public bool Mask { get; init; }
}

/// <summary>A connection point of a placed symbol, in world coordinates. Used for wire endpoints and snapping.</summary>
public sealed record PinMarkerRenderItem : RenderItem
{
    public required LocalPinRef Pin { get; init; }

    public required Point2 Position { get; init; }

    /// <summary>The way a wire leaves this pin, on the page.</summary>
    public Direction Direction { get; init; }

    /// <summary>A wire ends on this pin anywhere in the project; only a free pin draws a marker (SY-03).</summary>
    public bool Connected { get; init; }

    /// <summary>DP-G3: a wire drawn on this page ends here. A connected pin with none drawn here gets a grey ring.</summary>
    public bool DrawnHere { get; init; }
}

/// <summary>The drawing of one wire: pin/off-sheet anchor, user vertices, pin/off-sheet anchor.</summary>
public sealed record WireRenderItem : RenderItem
{
    public required ValueList<Point2> Points { get; init; }

    /// <summary>The drawing this is: a wire can be drawn on a page more than once.</summary>
    public WireGraphicId? Graphic { get; init; }

    /// <summary>Its colour when wires are drawn in colour (WR-17); null: the drawing's wire colour.</summary>
    public SkiaSharp.SKColor? Colour { get; init; }

    /// <summary>The stripe of a two-colour wire, dashed over <see cref="Colour"/>.</summary>
    public SkiaSharp.SKColor? Stripe { get; init; }

    /// <summary>Its first end is on a pin, not an off-sheet arrow.</summary>
    public bool StartOnPin { get; init; }

    /// <summary>Its last end is on a pin, not an off-sheet arrow.</summary>
    public bool EndOnPin { get; init; }

    /// <summary>The way the wire leaves its first end.</summary>
    public Direction StartLeaving { get; init; }

    /// <summary>The way the wire leaves its last end.</summary>
    public Direction EndLeaving { get; init; }
}

/// <summary>A wire's number on the page (WR-16). Its owner is the wire, so a click on it selects the wire; its offset belongs to the drawing.</summary>
public sealed record WireLabelRenderItem : RenderItem
{
    public required WireGraphicId Graphic { get; init; }

    public required Point2 Position { get; init; }

    public required string Text { get; init; }

    public required double HeightMm { get; init; }

    /// <summary>It reads upward, along a vertical segment.</summary>
    public bool Vertical { get; init; }
}

public sealed record LabelRenderItem : RenderItem
{
    public required Point2 Position { get; init; }

    public required string Text { get; init; }

    public double HeightMm { get; init; } = 2.5;

    public Rotation Rotation { get; init; } = Rotation.R0;
}

public sealed record OffSheetMarkerRenderItem : RenderItem
{
    public required Point2 Position { get; init; }

    public required Direction Direction { get; init; }
}

/// <summary>
/// A cross-reference annotation, e.g. "2.3B" (docs/06-harness-engine.md section 3): where an off-sheet wire end
/// continues (owner: its wire graphic) or where a device's other symbols are (owner: the symbol). Derived from
/// the Engine's cross-references on every build, never persisted.
/// </summary>
public sealed record CrossReferenceRenderItem : RenderItem
{
    public required Point2 Position { get; init; }

    public required string Text { get; init; }

    public required double HeightMm { get; init; }

    /// <summary>True when an off-sheet reference has no counterpart (XR-04).</summary>
    public bool IsUnresolved { get; init; }

    /// <summary>Target sheet for jump navigation (XR-05).</summary>
    public SheetId? TargetSheet { get; init; }

    /// <summary>Target entity for selection after jump (XR-05).</summary>
    public EntityRef? TargetEntity { get; init; }

    /// <summary>Target position to center viewport on jump (XR-05).</summary>
    public Point2? TargetPosition { get; init; }
}
