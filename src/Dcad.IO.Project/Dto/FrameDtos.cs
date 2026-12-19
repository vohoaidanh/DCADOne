// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json.Serialization;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Dto;

/// <summary>CR-35: the line style of an element in the file; what is left out is the default (0.35 mm, the frame colour).</summary>
internal sealed class PenDto
{
    public double? WidthMm { get; set; }

    public PenRole? Role { get; set; }
}

/// <summary>CR-35: an element of a title block or a plot frame in the file. One DTO per kind, told apart by <c>kind</c>; a new kind
/// is a new DTO here and a case in <c>PlotFrameMapper</c>.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(LineElementDto), "line")]
[JsonDerivedType(typeof(RectangleElementDto), "rect")]
[JsonDerivedType(typeof(TextElementDto), "text")]
[JsonDerivedType(typeof(PolylineElementDto), "polyline")]
[JsonDerivedType(typeof(CircleElementDto), "circle")]
[JsonDerivedType(typeof(ArcElementDto), "arc")]
internal abstract class FrameElementDto
{
    public required string Id { get; set; }

    public bool? Locked { get; set; }
}

internal sealed class LineElementDto : FrameElementDto
{
    public required double X1 { get; set; }

    public required double Y1 { get; set; }

    public required double X2 { get; set; }

    public required double Y2 { get; set; }

    public PenDto? Pen { get; set; }
}

internal sealed class RectangleElementDto : FrameElementDto
{
    public required double X { get; set; }

    public required double Y { get; set; }

    public required double Width { get; set; }

    public required double Height { get; set; }

    public PenDto? Pen { get; set; }

    public bool? Filled { get; set; }
}

internal sealed class PolylineElementDto : FrameElementDto
{
    public required List<PointDto> Points { get; set; }

    public bool? Closed { get; set; }

    public bool? Filled { get; set; }

    public PenDto? Pen { get; set; }
}

internal sealed class CircleElementDto : FrameElementDto
{
    public required double X { get; set; }

    public required double Y { get; set; }

    public required double Radius { get; set; }

    public bool? Filled { get; set; }

    public PenDto? Pen { get; set; }
}

internal sealed class ArcElementDto : FrameElementDto
{
    public required double X { get; set; }

    public required double Y { get; set; }

    public required double Radius { get; set; }

    public double? StartDeg { get; set; }

    public required double SweepDeg { get; set; }

    public PenDto? Pen { get; set; }
}

internal sealed class TextElementDto : FrameElementDto
{
    public required double X { get; set; }

    public required double Y { get; set; }

    public string? Text { get; set; }

    public TextAnchor? Anchor { get; set; }

    public double? HeightMm { get; set; }

    public double? RotationDeg { get; set; }

    public double? MaxWidthMm { get; set; }

    public PenRole? Role { get; set; }
}

internal sealed class TitleBlockDto
{
    public required string Id { get; set; }

    public string? Description { get; set; }

    public required double WidthMm { get; set; }

    public required double HeightMm { get; set; }

    public List<FrameElementDto>? Elements { get; set; }

    /// <summary>Read and left out: the names of fields that files before CR-46 list. Nothing used them.</summary>
    public List<string>? Fields { get; set; }

    public List<FrameFieldDto>? OwnFields { get; set; }
}

/// <summary>A field a title block defines (<see cref="FrameField"/>).</summary>
internal sealed class FrameFieldDto
{
    public required string Key { get; set; }

    public SortedDictionary<string, string>? Names { get; set; }

    public FieldOwner? Owner { get; set; }

    public FrameFieldKind? Kind { get; set; }

    public List<string>? Choices { get; set; }
}

internal sealed class TitleBlockPlacementDto
{
    public required TitleBlockDto Block { get; set; }

    public PlacementCorner? Corner { get; set; }

    public double? OffsetXMm { get; set; }

    public double? OffsetYMm { get; set; }
}

internal sealed class ReferenceGridDto
{
    public required int Columns { get; set; }

    public required int Rows { get; set; }

    public double? StripWidthMm { get; set; }
}

internal sealed class PageFormatDto
{
    public required string Paper { get; set; }

    public PaperOrientation? Orientation { get; set; }

    public required double WidthMm { get; set; }

    public required double HeightMm { get; set; }

    public double? MarginLeftMm { get; set; }

    public double? MarginTopMm { get; set; }

    public double? MarginRightMm { get; set; }

    public double? MarginBottomMm { get; set; }

    public required ReferenceGridDto Grid { get; set; }
}

internal sealed class PlotFrameDto
{
    public required string Id { get; set; }

    public string? Description { get; set; }

    /// <summary>Display names by language code.</summary>
    public SortedDictionary<string, string>? Names { get; set; }

    public required PageFormatDto Format { get; set; }

    public List<TitleBlockPlacementDto>? TitleBlocks { get; set; }

    public List<FrameElementDto>? Elements { get; set; }
}
