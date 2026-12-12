// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.IO.Project.Dto;

/// <summary>
/// One part: <c>parts/&lt;mfr&gt;/&lt;mpn&gt;.json</c> in a project (embedded copy, ADR 0012) or in a library
/// (docs/14-library-sharing.md). Lists keep their order (ports, pins and links are ordered by the author).
/// </summary>
internal sealed class PartFileDto : FileDto
{
    public required PartId Id { get; set; }

    public required string Manufacturer { get; set; }

    public required string Mpn { get; set; }

    public string? Description { get; set; }

    public required ProductGroupId Group { get; set; }

    public string? TagPrefix { get; set; }

    /// <summary>ADR 0023 §2: the technical data by property id.</summary>
    public SortedDictionary<string, string>? Properties { get; set; }

    /// <summary>ADR 0023 §2 (CR-19): the part's own property definitions; absent when it has none.</summary>
    public List<AttributeDefDto>? FreeProperties { get; set; }

    /// <summary>CR-19: the text fields a placed symbol of the part shows besides the defaults.</summary>
    public List<string>? ShownTexts { get; set; }

    /// <summary>CR-21: how the part's symbol texts look, by field or kind.</summary>
    public SortedDictionary<string, TextStyleDto>? TextStyles { get; set; }

    public List<PortDto>? ConnectionPoints { get; set; }

    public List<InternalLinkDto>? InternalLinks { get; set; }

    public DynamicLinkRule? DynamicLinks { get; set; }

    public List<PartFunctionDto>? Functions { get; set; }

    /// <summary>ADR 0020 §3: the symbols this part is the default of.</summary>
    public List<SymbolRef>? DefaultFor { get; set; }

    public PartTemplateDto? Template { get; set; }

    public PartId? DerivedFrom { get; set; }

    public ProvenanceDto? Provenance { get; set; }

    public required Completeness Completeness { get; set; }

    public required int Revision { get; set; }

    public string? SourceLibrary { get; set; }

    public HousingDto? Housing { get; set; }

    public TerminalDto? Terminal { get; set; }

    public SealDto? Seal { get; set; }

    public WireTypeDto? WireType { get; set; }

    public CableDataDto? Cable { get; set; }

    public MechanicalDto? Mechanical { get; set; }

    public ExtDto? Ext { get; set; }
}

internal sealed class PartTemplateDto
{
    public string? ValueAttribute { get; set; }

    /// <summary>CR-19: the quantity of the value (<c>current</c>).</summary>
    public string? Quantity { get; set; }

    public List<string>? Presets { get; set; }

    /// <summary>Written only when true.</summary>
    public bool? PinRating { get; set; }
}

internal sealed class PortDto
{
    public required string Id { get; set; }

    public required PortKind Kind { get; set; }

    public List<PinDefDto>? Pins { get; set; }

    public bool? Dynamic { get; set; }

    public PartIdList? Mating { get; set; }
}

internal sealed class PinDefDto
{
    public required string Id { get; set; }

    public string? Name { get; set; }

    public PinRole? Role { get; set; }

    public PinDirection? Direction { get; set; }

    public double? MaxCurrentA { get; set; }

    public double? RecommendedCsaMm2 { get; set; }

    public IoChannelDto? Io { get; set; }
}

internal sealed class IoChannelDto
{
    public required IoKind Kind { get; set; }

    public List<IoKind>? AltKinds { get; set; }

    public double? MaxCurrentA { get; set; }

    public double? PeakCurrentA { get; set; }

    public double? PwmMaxHz { get; set; }

    public double? RangeMin { get; set; }

    public double? RangeMax { get; set; }

    public string? Unit { get; set; }

    public string? Channel { get; set; }
}

internal sealed class InternalLinkDto
{
    public required LocalPinDto A { get; set; }

    public required LocalPinDto B { get; set; }

    public required InternalLinkKind Kind { get; set; }
}

internal sealed class SymbolAnchorDto
{
    public required string Name { get; set; }

    public required PointDto Point { get; set; }

    public HorizontalAlign? HAlign { get; set; }
}

internal sealed class PartFunctionDto
{
    public required string Id { get; set; }

    public required FunctionTypeId Type { get; set; }

    public string? Name { get; set; }

    /// <summary>Sorted by point name.</summary>
    public List<FunctionPointDto>? Points { get; set; }

    /// <summary>The piece's values by its block's fields (ADR 0023 §8).</summary>
    public SortedDictionary<string, string>? Values { get; set; }

    public List<FunctionTypeId>? Alternatives { get; set; }

    public SymbolRef? Symbol { get; set; }
}

internal sealed class FunctionPointDto
{
    public required string Point { get; set; }

    public required string Port { get; set; }

    public required string Pin { get; set; }
}

internal sealed class ProvenanceDto
{
    public required string Source { get; set; }

    public string? File { get; set; }

    public DateTimeOffset? ImportedAt { get; set; }

    public string? License { get; set; }
}

internal sealed class HousingDto
{
    public List<CavityDefDto>? Cavities { get; set; }

    public HousingGender? Gender { get; set; }

    public bool? Sealed { get; set; }

    public PartIdList? Mating { get; set; }

    public List<PrimitiveDto>? FaceOutline { get; set; }

    public FaceViewDirection? FaceView { get; set; }

    public PartId? CavityPlug { get; set; }
}

internal sealed class CavityDefDto
{
    public required string Id { get; set; }

    public PartIdList? Terminals { get; set; }

    public PointDto? Position { get; set; }

    public double? SizeMm { get; set; }
}

internal sealed class TerminalDto
{
    public TerminalKind? Kind { get; set; }

    public required double CsaMinMm2 { get; set; }

    public required double CsaMaxMm2 { get; set; }

    public double? InsulationDiaMinMm { get; set; }

    public double? InsulationDiaMaxMm { get; set; }

    public double? StripLengthMm { get; set; }

    public string? StudSize { get; set; }

    public PartIdList? Seals { get; set; }
}

internal sealed class SealDto
{
    public required double WireDiaMinMm { get; set; }

    public required double WireDiaMaxMm { get; set; }
}

internal sealed class WireTypeDto
{
    public required double CsaMm2 { get; set; }

    public int? Awg { get; set; }

    public required double OuterDiaMm { get; set; }

    public string? Standard { get; set; }

    public string? Designation { get; set; }

    public string? TempClass { get; set; }
}

internal sealed class CableDataDto
{
    public List<CableCoreDefDto>? Cores { get; set; }

    public bool? Shielded { get; set; }

    public double? OuterDiaMm { get; set; }

    public List<CorePairDto>? TwistedPairs { get; set; }
}

internal sealed class CableCoreDefDto
{
    public required string Id { get; set; }

    public required string Color { get; set; }

    public required double CsaMm2 { get; set; }
}

internal sealed class CorePairDto
{
    public required string A { get; set; }

    public required string B { get; set; }
}

internal sealed class MechanicalDto
{
    public double? WidthMm { get; set; }

    public double? HeightMm { get; set; }

    public double? DepthMm { get; set; }

    public MountingKind? Mounting { get; set; }

    public List<PrimitiveDto>? FrontView { get; set; }

    public List<PointDto>? MountingHoles { get; set; }

    public List<PrimitiveDto>? Cutout { get; set; }
}
