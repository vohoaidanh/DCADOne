// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Dto;

/// <summary><c>project.json</c>: meta, settings and project-wide tables.</summary>
internal sealed class ProjectFileDto : FileDto
{
    public required MetaDto Meta { get; set; }

    public SettingsDto? Settings { get; set; }

    public List<LocationDto>? Locations { get; set; }

    public List<ColorDto>? ColorTable { get; set; }

    public List<SheetTemplateDto>? SheetTemplates { get; set; }

    public List<OptionDto>? Options { get; set; }

    public List<ConfigurationDto>? Configurations { get; set; }

    public List<RevisionDto>? Revisions { get; set; }
}

internal sealed class MetaDto
{
    public required string Name { get; set; }

    public string? Description { get; set; }

    public string? Author { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    public SortedDictionary<string, string>? Properties { get; set; }
}

internal sealed class SettingsDto
{
    public string? ColorPreset { get; set; }

    public WireNumberingDto? WireNumbering { get; set; }

    public WireSizeDisplay? WireSizeDisplay { get; set; }

    /// <summary>CR-24: the unit each quantity is shown in, by quantity id.</summary>
    public SortedDictionary<string, string>? Units { get; set; }

    public double? DefaultWireEndAllowanceMm { get; set; }

    public double? BundleFactor { get; set; }

    public double? DefaultSegmentToleranceMm { get; set; }

    public PrintDto? Print { get; set; }

    public string? DefaultSheetTemplateId { get; set; }

    public DrawingDto? Drawing { get; set; }
}

internal sealed class DrawingDto
{
    public string? TagFormat { get; set; }

    public string? CrossReferenceFormat { get; set; }

    public bool? ShowPinNumbers { get; set; }

    public bool? ShowWireNumbers { get; set; }

    public bool? ShowSignalNames { get; set; }

    public bool? ShowWireColours { get; set; }

    public bool? ShowWireSpecs { get; set; }

    public bool? ShowSpareContacts { get; set; }

    public string? GroundSymbol { get; set; }

    /// <summary>CR-21: the project's look of each kind of symbol text.</summary>
    public SortedDictionary<string, TextStyleDto>? TextStyles { get; set; }
}

internal sealed class WireNumberingDto
{
    public WireNumberingScheme? Scheme { get; set; }

    public int? Start { get; set; }

    public string? Prefix { get; set; }
}

internal sealed class PrintDto
{
    public string? Language { get; set; }

    public string? Paper { get; set; }

    public double? TileOverlapMm { get; set; }
}

internal sealed class LocationDto
{
    public required string Code { get; set; }

    public required string Name { get; set; }

    public Guid? Harness { get; set; }
}

internal sealed class ColorDto
{
    public required string Code { get; set; }

    /// <summary><c>#RRGGBB</c>.</summary>
    public required string Rgb { get; set; }

    public SortedDictionary<string, string>? Names { get; set; }
}

internal sealed class SheetTemplateDto
{
    public required string Id { get; set; }

    public string? Description { get; set; }

    /// <summary>CR-34: display names by language code.</summary>
    public SortedDictionary<string, string>? Names { get; set; }

    public required string Paper { get; set; }

    public PaperOrientation? Orientation { get; set; }

    public required double WidthMm { get; set; }

    public required double HeightMm { get; set; }

    public required int ZoneColumns { get; set; }

    public required int ZoneRows { get; set; }

    public List<string>? TitleBlockFields { get; set; }

    public double? MarginLeftMm { get; set; }

    public double? MarginTopMm { get; set; }

    public double? MarginRightMm { get; set; }

    public double? MarginBottomMm { get; set; }

    public double? ZoneStripWidthMm { get; set; }

    public double? TitleBlockWidthMm { get; set; }

    public double? TitleBlockHeightMm { get; set; }

    public bool? HasTitleBlock { get; set; }

    /// <summary>CR-34: the blocks of the page (title block, revision table, ...); none = the standard title block.</summary>
    public List<PageBlockDto>? Blocks { get; set; }
}

internal sealed class OptionDto
{
    public required string Code { get; set; }

    public string? Description { get; set; }
}

internal sealed class ConfigurationDto
{
    public required string Name { get; set; }

    public List<string>? Options { get; set; }
}

internal sealed class RevisionDto
{
    public required string Rev { get; set; }

    public required DateTimeOffset Date { get; set; }

    public string? Author { get; set; }

    public string? Description { get; set; }

    public List<Guid>? ReleasedHarnesses { get; set; }
}

/// <summary>CR-34: a library template file (<c>templates/&lt;namespace&gt;/&lt;name&gt;.json</c>): the template in the same form the project file uses.</summary>
internal sealed class TemplateFileDto : FileDto
{
    public required SheetTemplateDto Template { get; set; }
}
