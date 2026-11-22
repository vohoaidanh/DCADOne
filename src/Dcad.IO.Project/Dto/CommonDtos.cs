// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Serialization;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.IO.Project.Dto;

// File-format types (docs/05-file-format.md). Property names become camelCase JSON names; null means "omitted"
// and maps to the model default. Declaration order is the written property order.

/// <summary>CR-21: a text style; every member optional ("color" is "#RRGGBB").</summary>
internal sealed class TextStyleDto
{
    public double? Height { get; set; }

    public string? Font { get; set; }

    public string? Color { get; set; }

    public bool? Bold { get; set; }

    public bool? Italic { get; set; }

    public bool? Frame { get; set; }

    public bool? Mask { get; set; }
}

internal sealed class PointDto
{
    public required double X { get; set; }

    public required double Y { get; set; }
}

internal sealed class LocalPinDto
{
    public required string Port { get; set; }

    public required string Pin { get; set; }
}

internal sealed class PinRefDto
{
    public required Guid Device { get; set; }

    public required string Port { get; set; }

    public required string Pin { get; set; }
}

/// <summary>Root of every file: the format version comes first.</summary>
internal abstract class FileDto
{
    [JsonPropertyOrder(-1)]
    public required int FormatVersion { get; set; }
}

/// <summary>Extension data of one entity: <c>pluginId.type</c> → any JSON value.</summary>
internal sealed class ExtDto : SortedDictionary<string, JsonElement>
{
    public ExtDto()
        : base(StringComparer.Ordinal)
    {
    }
}

/// <summary>Primitive graphics of symbols, face views, outlines and sheet graphics (mm, local coordinates).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(LineDto), "line")]
[JsonDerivedType(typeof(PolylineDto), "polyline")]
[JsonDerivedType(typeof(ArcDto), "arc")]
[JsonDerivedType(typeof(CircleDto), "circle")]
[JsonDerivedType(typeof(RectangleDto), "rect")]
[JsonDerivedType(typeof(TextPrimitiveDto), "text")]
[JsonDerivedType(typeof(PathDto), "path")]
[JsonDerivedType(typeof(EllipseDto), "ellipse")]
internal abstract class PrimitiveDto
{
    public PrimitiveStyleDto? Style { get; set; }

    /// <summary>The library symbol pin the primitive belongs to (ADR 0020 §6); written only when set.</summary>
    public string? Pin { get; set; }
}

internal sealed class PrimitiveStyleDto
{
    public string? Stroke { get; set; }

    public double? StrokeWidthMm { get; set; }

    public string? Fill { get; set; }

    public DashStyle? Dash { get; set; }
}

internal sealed class LineDto : PrimitiveDto
{
    public required PointDto From { get; set; }

    public required PointDto To { get; set; }
}

internal sealed class PolylineDto : PrimitiveDto
{
    public required List<PointDto> Points { get; set; }

    public bool? Closed { get; set; }
}

internal sealed class ArcDto : PrimitiveDto
{
    public required PointDto Center { get; set; }

    public required double Radius { get; set; }

    public required double StartAngleDeg { get; set; }

    public required double SweepAngleDeg { get; set; }
}

internal sealed class CircleDto : PrimitiveDto
{
    public required PointDto Center { get; set; }

    public required double Radius { get; set; }
}

internal sealed class RectangleDto : PrimitiveDto
{
    public required PointDto Corner1 { get; set; }

    public required PointDto Corner2 { get; set; }
}

internal sealed class TextPrimitiveDto : PrimitiveDto
{
    public required PointDto Position { get; set; }

    public required string Text { get; set; }

    public required double HeightMm { get; set; }

    public HorizontalAlign? HAlign { get; set; }

    public VerticalAlign? VAlign { get; set; }

    public int? Rotation { get; set; }
}

internal sealed class PathDto : PrimitiveDto
{
    public required string Data { get; set; }
}

internal sealed class EllipseDto : PrimitiveDto
{
    public required PointDto Center { get; set; }

    public required double RadiusX { get; set; }

    public required double RadiusY { get; set; }
}

internal sealed class PartIdList : List<PartId>;
