// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json.Serialization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Dto;

/// <summary><c>sheets/&lt;sheet-id&gt;.json</c>: one schematic sheet; its collections sorted by id.</summary>
internal sealed class SheetFileDto : FileDto
{
    public required Guid Id { get; set; }

    public required int Number { get; set; }

    public string? Kind { get; set; }

    public Guid? Harness { get; set; }

    public string? Title { get; set; }

    public required string PlotFrame { get; set; }

    public SortedDictionary<string, string>? TitleBlock { get; set; }

    public List<SymbolDto>? Symbols { get; set; }

    public List<WireGraphicDto>? WireGraphics { get; set; }

    public List<LabelDto>? Labels { get; set; }

    public List<TextDto>? Texts { get; set; }

    public List<GraphicDto>? Graphics { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class SymbolDto
{
    public required Guid Id { get; set; }

    public required Guid Device { get; set; }

    /// <summary>ADR 0023 §3: the id of the device function drawn; absent = the generated box.</summary>
    public string? Function { get; set; }

    /// <summary>ADR 0023 §2: the library symbol it draws the function with; absent = the function's own, else its block's first.</summary>
    public SymbolRef? Symbol { get; set; }

    /// <summary>CR-50: the functions a channel box draws, in order; absent for every other symbol.</summary>
    public List<BoxFunctionDto>? Box { get; set; }

    public required PointDto Position { get; set; }

    /// <summary>Degrees counter-clockwise: 90, 180 or 270 (0 is omitted).</summary>
    public int? Rotation { get; set; }

    public bool? Mirrored { get; set; }

    /// <summary>CR-19: what differs from each text field's default, by field; absent when nothing does.</summary>
    public Dictionary<string, SymbolTextDto>? Texts { get; set; }

    public ExtDto? Ext { get; set; }
}

/// <summary>CR-50: one function of a channel box; <c>side</c> absent = where its kind belongs.</summary>
internal sealed class BoxFunctionDto
{
    public required string Function { get; set; }

    public BoxSide? Side { get; set; }
}

/// <summary>A symbol text as it differs from its default: shown (absent = default), where it was put by hand, vertical.</summary>
internal sealed class SymbolTextDto
{
    public bool? Shown { get; set; }

    /// <summary>The text's centre in the symbol's own drawing, once moved by hand.</summary>
    public PointDto? At { get; set; }

    /// <summary>The first CR-19 form: an offset on the page from the default place. Read and dropped (the text goes back to
    /// its default place: an offset on the page cannot follow the symbol when it turns); never written.</summary>
    public double? X { get; set; }

    /// <summary>See <see cref="X"/>.</summary>
    public double? Y { get; set; }

    /// <summary>CR-21: degrees counter-clockwise on the page, 90 / 180 / 270 (0 is omitted).</summary>
    public int? Rotation { get; set; }

    /// <summary>CR-21: its own look.</summary>
    public TextStyleDto? Style { get; set; }

    /// <summary>The CR-19 form of a 90° text; read as <see cref="Rotation"/> 90, never written.</summary>
    public bool? Vertical { get; set; }
}

internal sealed class WireGraphicDto
{
    public required Guid Id { get; set; }

    public required Guid Wire { get; set; }

    public required AnchorDto Start { get; set; }

    public required AnchorDto End { get; set; }

    public List<PointDto>? Vertices { get; set; }

    /// <summary>Written only when vertices do not already say it: with vertices a drawing is manual, without them auto.</summary>
    public WireRouting? Routing { get; set; }

    public ExtDto? Ext { get; set; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(PinAnchorDto), "pin")]
[JsonDerivedType(typeof(OffSheetAnchorDto), "offSheet")]
internal abstract class AnchorDto;

internal sealed class PinAnchorDto : AnchorDto
{
    public required Guid Symbol { get; set; }

    public required string Port { get; set; }

    public required string Pin { get; set; }
}

internal sealed class OffSheetAnchorDto : AnchorDto
{
    public required PointDto Position { get; set; }

    public required Direction Direction { get; set; }
}

internal sealed class LabelDto
{
    public required Guid Id { get; set; }

    public required string Signal { get; set; }

    public required PointDto Position { get; set; }

    public Guid? Wire { get; set; }

    public int? Rotation { get; set; }

    public double? HeightMm { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class TextDto
{
    public required Guid Id { get; set; }

    public required string Text { get; set; }

    public required PointDto Position { get; set; }

    public double? HeightMm { get; set; }

    public int? Rotation { get; set; }

    public HorizontalAlign? HAlign { get; set; }

    public VerticalAlign? VAlign { get; set; }

    public bool? Bold { get; set; }

    public bool? Italic { get; set; }

    public bool? Framed { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class GraphicDto
{
    public required Guid Id { get; set; }

    public required PrimitiveDto Primitive { get; set; }

    public string? AssetHash { get; set; }

    public ExtDto? Ext { get; set; }
}
