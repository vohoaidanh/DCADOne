// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary><c>project.json</c> ↔ meta, settings and project tables.</summary>
internal static class ProjectFileMapper
{
    private static readonly ProjectSettings DefaultSettings = new();

    public static ProjectFileDto ToDto(ProjectDocument doc) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Meta = new MetaDto
        {
            Name = doc.Meta.Name,
            Description = Map.Text(doc.Meta.Description),
            Author = Map.Text(doc.Meta.Author),
            CreatedAt = doc.Meta.CreatedAt,
            Properties = Map.Strings(doc.Meta.Properties),
        },
        Settings = Settings(doc.Settings),
        Locations = Map.List(doc.Locations.Values, l => new LocationDto { Code = l.Code, Name = l.Name, Harness = l.HarnessId?.Value }),
        ColorTable = Map.List(doc.ColorTable.Values, c => new ColorDto { Code = c.Code, Rgb = Map.Rgb(c.Rgb), Names = Map.Strings(c.Names) }),
        SheetTemplates = Map.List(doc.SheetTemplates.Values, t => new SheetTemplateDto
        {
            Id = t.Id,
            Paper = t.Paper,
            Orientation = Map.Value(t.Orientation, PaperOrientation.Landscape),
            WidthMm = t.WidthMm,
            HeightMm = t.HeightMm,
            ZoneColumns = t.ZoneColumns,
            ZoneRows = t.ZoneRows,
            TitleBlockFields = Map.List(t.TitleBlockFields, f => f),
            MarginLeftMm = t.MarginLeftMm == 20.0 ? null : t.MarginLeftMm,
            MarginTopMm = t.MarginTopMm == 5.0 ? null : t.MarginTopMm,
            MarginRightMm = t.MarginRightMm == 5.0 ? null : t.MarginRightMm,
            MarginBottomMm = t.MarginBottomMm == 5.0 ? null : t.MarginBottomMm,
            ZoneStripWidthMm = t.ZoneStripWidthMm == 5.0 ? null : t.ZoneStripWidthMm,
            TitleBlockWidthMm = t.TitleBlockWidthMm == 180.0 ? null : t.TitleBlockWidthMm,
            TitleBlockHeightMm = t.TitleBlockHeightMm == 40.0 ? null : t.TitleBlockHeightMm,
            HasTitleBlock = t.HasTitleBlock ? null : false,
        }),
        Options = Map.List(doc.Options.Values, o => new OptionDto { Code = o.Code, Description = Map.Text(o.Description) }),
        Configurations = Map.List(doc.Configurations.Values, c => new ConfigurationDto { Name = c.Name, Options = Map.List(c.OptionCodes, o => o) }),
        Revisions = Map.List(doc.Revisions, r => new RevisionDto
        {
            Rev = r.Rev,
            Date = r.Date,
            Author = Map.Text(r.Author),
            Description = Map.Text(r.Description),
            ReleasedHarnesses = Map.List(r.ReleasedHarnessIds, h => h.Value),
        }),
    };

    public static ProjectDocument FromDto(ProjectFileDto dto) => new()
    {
        Meta = new ProjectMeta
        {
            Name = dto.Meta.Name,
            Description = dto.Meta.Description ?? string.Empty,
            Author = dto.Meta.Author ?? string.Empty,
            CreatedAt = dto.Meta.CreatedAt,
            Properties = Map.Strings(dto.Meta.Properties),
        },
        Settings = Settings(dto.Settings),
        Locations = Map.Index(
            (dto.Locations ?? []).Select(l => new Location(l.Code, l.Name) { HarnessId = l.Harness is { } h ? new HarnessId(h) : null }),
            l => l.Code,
            "location"),
        ColorTable = Map.Index(
            (dto.ColorTable ?? []).Select(c => new ColorDefinition(c.Code, Map.Rgb(c.Rgb)) { Names = Map.Strings(c.Names) }),
            c => c.Code,
            "color"),
        SheetTemplates = Map.Index(
            (dto.SheetTemplates ?? []).Select(t => new SheetTemplate
            {
                Id = t.Id,
                Paper = t.Paper,
                Orientation = t.Orientation ?? PaperOrientation.Landscape,
                WidthMm = t.WidthMm,
                HeightMm = t.HeightMm,
                ZoneColumns = t.ZoneColumns,
                ZoneRows = t.ZoneRows,
                TitleBlockFields = Map.List(t.TitleBlockFields, f => f),
                MarginLeftMm = t.MarginLeftMm ?? 20.0,
                MarginTopMm = t.MarginTopMm ?? 5.0,
                MarginRightMm = t.MarginRightMm ?? 5.0,
                MarginBottomMm = t.MarginBottomMm ?? 5.0,
                ZoneStripWidthMm = t.ZoneStripWidthMm ?? 5.0,
                TitleBlockWidthMm = t.TitleBlockWidthMm ?? 180.0,
                TitleBlockHeightMm = t.TitleBlockHeightMm ?? 40.0,
                HasTitleBlock = t.HasTitleBlock ?? true,
            }),
            t => t.Id,
            "sheet template"),
        Options = Map.Index((dto.Options ?? []).Select(o => new VariantOption(o.Code, o.Description ?? string.Empty)), o => o.Code, "option"),
        Configurations = Map.Index(
            (dto.Configurations ?? []).Select(c => new VariantConfiguration(c.Name) { OptionCodes = Map.List(c.Options, o => o) }),
            c => c.Name,
            "configuration"),
        Revisions = Map.List(dto.Revisions, r => new Revision(r.Rev, r.Date, r.Author ?? string.Empty, r.Description ?? string.Empty)
        {
            ReleasedHarnessIds = Map.List(r.ReleasedHarnesses, h => new HarnessId(h)),
        }),
    };

    private static SettingsDto? Settings(ProjectSettings s)
    {
        if (s == DefaultSettings)
        {
            return null;
        }

        var d = DefaultSettings;
        return new SettingsDto
        {
            ColorPreset = s.ColorPreset == d.ColorPreset ? null : s.ColorPreset,
            WireNumbering = s.WireNumbering == d.WireNumbering
                ? null
                : new WireNumberingDto
                {
                    Scheme = Map.Value(s.WireNumbering.Scheme, d.WireNumbering.Scheme),
                    Start = Map.Value(s.WireNumbering.Start, d.WireNumbering.Start),
                    Prefix = Map.Text(s.WireNumbering.Prefix),
                },
            WireSizeDisplay = Map.Value(s.WireSizeDisplay, d.WireSizeDisplay),
            DefaultWireEndAllowanceMm = Map.Number(s.DefaultWireEndAllowanceMm, d.DefaultWireEndAllowanceMm),
            BundleFactor = Map.Number(s.BundleFactor, d.BundleFactor),
            DefaultSegmentToleranceMm = Map.Number(s.DefaultSegmentToleranceMm, d.DefaultSegmentToleranceMm),
            Print = s.Print == d.Print
                ? null
                : new PrintDto
                {
                    Language = s.Print.Language == d.Print.Language ? null : s.Print.Language,
                    Paper = s.Print.Paper == d.Print.Paper ? null : s.Print.Paper,
                    TileOverlapMm = Map.Number(s.Print.TileOverlapMm, d.Print.TileOverlapMm),
                },
            DefaultSheetTemplateId = s.DefaultSheetTemplateId == d.DefaultSheetTemplateId ? null : s.DefaultSheetTemplateId,
            Drawing = s.Drawing == d.Drawing
                ? null
                : new DrawingDto
                {
                    TagFormat = s.Drawing.TagFormat == d.Drawing.TagFormat ? null : s.Drawing.TagFormat,
                    CrossReferenceFormat = s.Drawing.CrossReferenceFormat == d.Drawing.CrossReferenceFormat ? null : s.Drawing.CrossReferenceFormat,
                    ShowPinNumbers = Map.Value(s.Drawing.ShowPinNumbers, d.Drawing.ShowPinNumbers),
                    ShowWireNumbers = Map.Value(s.Drawing.ShowWireNumbers, d.Drawing.ShowWireNumbers),
                    ShowWireColours = Map.Value(s.Drawing.ShowWireColours, d.Drawing.ShowWireColours),
                    ShowWireSpecs = Map.Value(s.Drawing.ShowWireSpecs, d.Drawing.ShowWireSpecs),
                    DefaultSymbols = s.Drawing.DefaultSymbols == d.Drawing.DefaultSymbols
                        ? null
                        : new SortedDictionary<string, List<DefaultSymbolDto>>(
                            s.Drawing.DefaultSymbols.ToDictionary(
                                e => e.Key.Value,
                                e => e.Value.Select(x => new DefaultSymbolDto { Role = x.Role, Symbol = x.Symbol }).ToList()),
                            StringComparer.Ordinal),
                },
        };
    }

    private static ProjectSettings Settings(SettingsDto? s)
    {
        var d = DefaultSettings;
        if (s is null)
        {
            return d;
        }

        return new ProjectSettings
        {
            ColorPreset = s.ColorPreset ?? d.ColorPreset,
            WireNumbering = s.WireNumbering is { } n
                ? new WireNumbering
                {
                    Scheme = n.Scheme ?? d.WireNumbering.Scheme,
                    Start = n.Start ?? d.WireNumbering.Start,
                    Prefix = n.Prefix ?? d.WireNumbering.Prefix,
                }
                : d.WireNumbering,
            WireSizeDisplay = s.WireSizeDisplay ?? d.WireSizeDisplay,
            DefaultWireEndAllowanceMm = s.DefaultWireEndAllowanceMm ?? d.DefaultWireEndAllowanceMm,
            BundleFactor = s.BundleFactor ?? d.BundleFactor,
            DefaultSegmentToleranceMm = s.DefaultSegmentToleranceMm ?? d.DefaultSegmentToleranceMm,
            Print = s.Print is { } p
                ? new PrintSettings
                {
                    Language = p.Language ?? d.Print.Language,
                    Paper = p.Paper ?? d.Print.Paper,
                    TileOverlapMm = p.TileOverlapMm ?? d.Print.TileOverlapMm,
                }
                : d.Print,
            DefaultSheetTemplateId = s.DefaultSheetTemplateId ?? d.DefaultSheetTemplateId,
            Drawing = s.Drawing is { } drawing
                ? new DrawingSettings
                {
                    TagFormat = drawing.TagFormat ?? d.Drawing.TagFormat,
                    CrossReferenceFormat = drawing.CrossReferenceFormat ?? d.Drawing.CrossReferenceFormat,
                    ShowPinNumbers = drawing.ShowPinNumbers ?? d.Drawing.ShowPinNumbers,
                    ShowWireNumbers = drawing.ShowWireNumbers ?? d.Drawing.ShowWireNumbers,
                    ShowWireColours = drawing.ShowWireColours ?? d.Drawing.ShowWireColours,
                    ShowWireSpecs = drawing.ShowWireSpecs ?? d.Drawing.ShowWireSpecs,
                    DefaultSymbols = drawing.DefaultSymbols is { } defaults
                        ? Map.Dictionary(
                            defaults.Select(e => new KeyValuePair<PartCategory, ValueList<DefaultSymbol>>(
                                PartCategory.TryParse(e.Key, out var category) ? category : throw new InvalidDataException($"'{e.Key}' is not a valid part category."),
                                Map.List(e.Value, x => new DefaultSymbol(x.Role, x.Symbol)))),
                            "category")
                        : d.Drawing.DefaultSymbols,
                }
                : d.Drawing,
        };
    }
}
