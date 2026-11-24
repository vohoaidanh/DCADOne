// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json.Serialization;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Dto;

/// <summary>CR-34: a block of a page template in the file. One DTO per kind of block, told apart by <c>kind</c>; a new kind of block
/// is a new DTO here and an entry in <c>PageBlockMapper</c>.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(CellBlockDto), "cells")]
[JsonDerivedType(typeof(TableBlockDto), "table")]
internal abstract class PageBlockDto
{
    public required string Id { get; set; }

    public string? Role { get; set; }

    public BlockAnchor? Anchor { get; set; }

    public double? OffsetXMm { get; set; }

    public double? OffsetYMm { get; set; }
}

internal sealed class CellBlockDto : PageBlockDto
{
    public required double Width { get; set; }

    public required double Height { get; set; }

    public bool? Frame { get; set; }

    public List<BlockLineDto>? Lines { get; set; }

    public List<BlockCellDto>? Cells { get; set; }
}

internal sealed class BlockLineDto
{
    public required double X1 { get; set; }

    public required double Y1 { get; set; }

    public required double X2 { get; set; }

    public required double Y2 { get; set; }

    public BlockLineWeight? Weight { get; set; }
}

internal sealed class BlockCellDto
{
    public required double X { get; set; }

    public required double Y { get; set; }

    public required double Width { get; set; }

    public required double Height { get; set; }

    public string? CaptionKey { get; set; }

    public string? Caption { get; set; }

    public string? Value { get; set; }

    public string? Fallback { get; set; }

    public CellTextSize? Size { get; set; }

    public double? FontSizeMm { get; set; }

    public BlockTextAlign? Align { get; set; }
}

internal sealed class TableBlockDto : PageBlockDto
{
    public required string Source { get; set; }

    public List<TableColumnDto>? Columns { get; set; }

    public int? Rows { get; set; }

    public double? RowHeightMm { get; set; }

    public double? HeaderHeightMm { get; set; }

    public bool? NewestFirst { get; set; }

    public bool? FillFromBottom { get; set; }
}

internal sealed class TableColumnDto
{
    public required double WidthMm { get; set; }

    public string? HeaderKey { get; set; }

    public string? Header { get; set; }

    public required string Value { get; set; }

    public BlockTextAlign? Align { get; set; }
}
