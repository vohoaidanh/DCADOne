// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary>
/// A page template and its blocks ↔ the file (CR-34). The one place that knows the file form of a template: the project file
/// uses it today, a template library file (T2) uses the same.
/// </summary>
internal static class SheetTemplateMapper
{
    private static readonly SheetTemplate Default = new() { Id = string.Empty, Paper = string.Empty, WidthMm = 0, HeightMm = 0, ZoneColumns = 0, ZoneRows = 0 };

    public static SheetTemplateDto ToDto(SheetTemplate t) => new()
    {
        Id = t.Id,
        Description = Map.Text(t.Description),
        Names = Map.Strings(t.Names),
        Paper = t.Paper,
        Orientation = Map.Value(t.Orientation, PaperOrientation.Landscape),
        WidthMm = t.WidthMm,
        HeightMm = t.HeightMm,
        ZoneColumns = t.ZoneColumns,
        ZoneRows = t.ZoneRows,
        TitleBlockFields = Map.List(t.TitleBlockFields, f => f),
        MarginLeftMm = t.MarginLeftMm == Default.MarginLeftMm ? null : t.MarginLeftMm,
        MarginTopMm = t.MarginTopMm == Default.MarginTopMm ? null : t.MarginTopMm,
        MarginRightMm = t.MarginRightMm == Default.MarginRightMm ? null : t.MarginRightMm,
        MarginBottomMm = t.MarginBottomMm == Default.MarginBottomMm ? null : t.MarginBottomMm,
        ZoneStripWidthMm = t.ZoneStripWidthMm == Default.ZoneStripWidthMm ? null : t.ZoneStripWidthMm,
        TitleBlockWidthMm = t.TitleBlockWidthMm == Default.TitleBlockWidthMm ? null : t.TitleBlockWidthMm,
        TitleBlockHeightMm = t.TitleBlockHeightMm == Default.TitleBlockHeightMm ? null : t.TitleBlockHeightMm,
        HasTitleBlock = t.HasTitleBlock ? null : false,
        Blocks = Map.List(t.Blocks, PageBlockMapper.ToDto),
    };

    public static SheetTemplate FromDto(SheetTemplateDto t) => new()
    {
        Id = t.Id,
        Description = t.Description ?? string.Empty,
        Names = Map.Strings(t.Names),
        Paper = t.Paper,
        Orientation = t.Orientation ?? PaperOrientation.Landscape,
        WidthMm = t.WidthMm,
        HeightMm = t.HeightMm,
        ZoneColumns = t.ZoneColumns,
        ZoneRows = t.ZoneRows,
        TitleBlockFields = Map.List(t.TitleBlockFields, f => f),
        MarginLeftMm = t.MarginLeftMm ?? Default.MarginLeftMm,
        MarginTopMm = t.MarginTopMm ?? Default.MarginTopMm,
        MarginRightMm = t.MarginRightMm ?? Default.MarginRightMm,
        MarginBottomMm = t.MarginBottomMm ?? Default.MarginBottomMm,
        ZoneStripWidthMm = t.ZoneStripWidthMm ?? Default.ZoneStripWidthMm,
        TitleBlockWidthMm = t.TitleBlockWidthMm ?? Default.TitleBlockWidthMm,
        TitleBlockHeightMm = t.TitleBlockHeightMm ?? Default.TitleBlockHeightMm,
        HasTitleBlock = t.HasTitleBlock ?? true,
        Blocks = Map.List(t.Blocks, PageBlockMapper.FromDto),
    };
}
