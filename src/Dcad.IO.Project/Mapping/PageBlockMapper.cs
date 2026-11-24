// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary>A page block ↔ its file form (CR-34). One case per kind of block: a new kind adds its DTO and a case in each direction.</summary>
internal static class PageBlockMapper
{
    private static readonly CellBlock CellDefault = new() { Id = string.Empty, Width = 0, Height = 0 };
    private static readonly TableBlock TableDefault = new() { Id = string.Empty, Source = string.Empty };
    private static readonly BlockCell CellFieldDefault = new() { X = 0, Y = 0, Width = 0, Height = 0 };

    public static PageBlockDto ToDto(PageBlock block)
    {
        PageBlockDto dto = block switch
        {
            CellBlock cells => new CellBlockDto
            {
                Id = cells.Id,
                Width = cells.Width,
                Height = cells.Height,
                Frame = cells.Frame == CellDefault.Frame ? null : cells.Frame,
                Lines = Map.List(cells.Lines, l => new BlockLineDto { X1 = l.X1, Y1 = l.Y1, X2 = l.X2, Y2 = l.Y2, Weight = Map.Value(l.Weight, BlockLineWeight.Medium) }),
                Cells = Map.List(cells.Cells, c => new BlockCellDto
                {
                    X = c.X,
                    Y = c.Y,
                    Width = c.Width,
                    Height = c.Height,
                    CaptionKey = Map.Text(c.CaptionKey),
                    Caption = Map.Text(c.Caption),
                    Value = Map.Text(c.Value),
                    Fallback = Map.Text(c.Fallback),
                    Size = Map.Value(c.Size, CellFieldDefault.Size),
                    FontSizeMm = c.FontSizeMm,
                    Align = Map.Value(c.Align, CellFieldDefault.Align),
                }),
            },
            TableBlock table => new TableBlockDto
            {
                Id = table.Id,
                Source = table.Source,
                Columns = Map.List(table.Columns, c => new TableColumnDto
                {
                    WidthMm = c.WidthMm,
                    HeaderKey = Map.Text(c.HeaderKey),
                    Header = Map.Text(c.Header),
                    Value = c.Value,
                    Align = Map.Value(c.Align, BlockTextAlign.Left),
                }),
                Rows = table.Rows == TableDefault.Rows ? null : table.Rows,
                RowHeightMm = table.RowHeightMm == TableDefault.RowHeightMm ? null : table.RowHeightMm,
                HeaderHeightMm = table.HeaderHeightMm == TableDefault.HeaderHeightMm ? null : table.HeaderHeightMm,
                NewestFirst = table.NewestFirst ? true : null,
                FillFromBottom = table.FillFromBottom ? true : null,
            },
            _ => throw new NotSupportedException($"No file form for the page block {block.GetType().Name}."),
        };

        dto.Role = Map.Text(block.Role);
        dto.Anchor = Map.Value(block.Anchor, BlockAnchor.BottomRight);
        dto.OffsetXMm = block.OffsetXMm == 0 ? null : block.OffsetXMm;
        dto.OffsetYMm = block.OffsetYMm == 0 ? null : block.OffsetYMm;
        return dto;
    }

    public static PageBlock FromDto(PageBlockDto dto) => dto switch
    {
        CellBlockDto cells => new CellBlock
        {
            Id = cells.Id,
            Role = cells.Role ?? string.Empty,
            Anchor = cells.Anchor ?? BlockAnchor.BottomRight,
            OffsetXMm = cells.OffsetXMm ?? 0,
            OffsetYMm = cells.OffsetYMm ?? 0,
            Width = cells.Width,
            Height = cells.Height,
            Frame = cells.Frame ?? CellDefault.Frame,
            Lines = Map.List(cells.Lines, l => new BlockLine(l.X1, l.Y1, l.X2, l.Y2, l.Weight ?? BlockLineWeight.Medium)),
            Cells = Map.List(cells.Cells, c => new BlockCell
            {
                X = c.X,
                Y = c.Y,
                Width = c.Width,
                Height = c.Height,
                CaptionKey = c.CaptionKey ?? string.Empty,
                Caption = c.Caption ?? string.Empty,
                Value = c.Value ?? string.Empty,
                Fallback = c.Fallback ?? string.Empty,
                Size = c.Size ?? CellFieldDefault.Size,
                FontSizeMm = c.FontSizeMm,
                Align = c.Align ?? CellFieldDefault.Align,
            }),
        },
        TableBlockDto table => new TableBlock
        {
            Id = table.Id,
            Role = table.Role ?? string.Empty,
            Anchor = table.Anchor ?? BlockAnchor.BottomRight,
            OffsetXMm = table.OffsetXMm ?? 0,
            OffsetYMm = table.OffsetYMm ?? 0,
            Source = table.Source,
            Columns = Map.List(table.Columns, c => new TableColumn
            {
                WidthMm = c.WidthMm,
                HeaderKey = c.HeaderKey ?? string.Empty,
                Header = c.Header ?? string.Empty,
                Value = c.Value,
                Align = c.Align ?? BlockTextAlign.Left,
            }),
            Rows = table.Rows ?? TableDefault.Rows,
            RowHeightMm = table.RowHeightMm ?? TableDefault.RowHeightMm,
            HeaderHeightMm = table.HeaderHeightMm ?? TableDefault.HeaderHeightMm,
            NewestFirst = table.NewestFirst ?? false,
            FillFromBottom = table.FillFromBottom ?? false,
        },
        _ => throw new NotSupportedException($"No page block for the file form {dto.GetType().Name}."),
    };
}
