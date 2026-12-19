// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary>
/// A plot frame, its title blocks and elements ↔ the file (CR-34 / CR-35). The one place that knows the file form of a plot frame:
/// the project file uses it for its own frames and a library file for one. A new kind of element adds its DTO and a case in each
/// direction of <see cref="ElementToDto"/> / <see cref="ElementFromDto"/>; nothing else changes.
/// </summary>
internal static class PlotFrameMapper
{
    private static readonly PageFormat FormatDefault = new() { Paper = string.Empty, WidthMm = 0, HeightMm = 0, Grid = new ReferenceGrid { Columns = 0, Rows = 0 } };
    private static readonly TitleBlockPlacement PlacementDefault = new() { Block = new TitleBlock { Id = string.Empty, WidthMm = 0, HeightMm = 0 } };
    private static readonly TextElement TextDefault = new() { Id = string.Empty, X = 0, Y = 0 };

    public static PlotFrameDto ToDto(PlotFrame frame) => new()
    {
        Id = frame.Id,
        Description = Map.Text(frame.Description),
        Names = Map.Strings(frame.Names),
        Format = FormatToDto(frame.Format),
        TitleBlocks = Map.List(frame.TitleBlocks, PlacementToDto),
        Elements = Map.List(frame.Elements, ElementToDto),
    };

    public static PlotFrame FromDto(PlotFrameDto dto) => new()
    {
        Id = dto.Id,
        Description = dto.Description ?? string.Empty,
        Names = Map.Strings(dto.Names),
        Format = FormatFromDto(dto.Format),
        TitleBlocks = Map.List(dto.TitleBlocks, PlacementFromDto),
        Elements = Map.List(dto.Elements, ElementFromDto),
    };

    private static PageFormatDto FormatToDto(PageFormat f) => new()
    {
        Paper = f.Paper,
        Orientation = Map.Value(f.Orientation, PaperOrientation.Landscape),
        WidthMm = f.WidthMm,
        HeightMm = f.HeightMm,
        MarginLeftMm = Map.Number(f.MarginLeftMm, FormatDefault.MarginLeftMm),
        MarginTopMm = Map.Number(f.MarginTopMm, FormatDefault.MarginTopMm),
        MarginRightMm = Map.Number(f.MarginRightMm, FormatDefault.MarginRightMm),
        MarginBottomMm = Map.Number(f.MarginBottomMm, FormatDefault.MarginBottomMm),
        Grid = new ReferenceGridDto { Columns = f.Grid.Columns, Rows = f.Grid.Rows, StripWidthMm = Map.Number(f.Grid.StripWidthMm, FormatDefault.Grid.StripWidthMm) },
    };

    private static PageFormat FormatFromDto(PageFormatDto f) => new()
    {
        Paper = f.Paper,
        Orientation = f.Orientation ?? PaperOrientation.Landscape,
        WidthMm = f.WidthMm,
        HeightMm = f.HeightMm,
        MarginLeftMm = f.MarginLeftMm ?? FormatDefault.MarginLeftMm,
        MarginTopMm = f.MarginTopMm ?? FormatDefault.MarginTopMm,
        MarginRightMm = f.MarginRightMm ?? FormatDefault.MarginRightMm,
        MarginBottomMm = f.MarginBottomMm ?? FormatDefault.MarginBottomMm,
        Grid = new ReferenceGrid { Columns = f.Grid.Columns, Rows = f.Grid.Rows, StripWidthMm = f.Grid.StripWidthMm ?? FormatDefault.Grid.StripWidthMm },
    };

    public static TitleBlockPlacementDto PlacementToDto(TitleBlockPlacement p) => new()
    {
        Block = BlockToDto(p.Block),
        Corner = Map.Value(p.Corner, PlacementDefault.Corner),
        OffsetXMm = Map.Number(p.OffsetXMm, PlacementDefault.OffsetXMm),
        OffsetYMm = Map.Number(p.OffsetYMm, PlacementDefault.OffsetYMm),
    };

    public static TitleBlockPlacement PlacementFromDto(TitleBlockPlacementDto p) => new()
    {
        Block = BlockFromDto(p.Block),
        Corner = p.Corner ?? PlacementDefault.Corner,
        OffsetXMm = p.OffsetXMm ?? PlacementDefault.OffsetXMm,
        OffsetYMm = p.OffsetYMm ?? PlacementDefault.OffsetYMm,
    };

    public static TitleBlockDto BlockToDto(TitleBlock b) => new()
    {
        Id = b.Id,
        Description = Map.Text(b.Description),
        WidthMm = b.WidthMm,
        HeightMm = b.HeightMm,
        Elements = Map.List(b.Elements, ElementToDto),
        OwnFields = Map.List(b.OwnFields, FieldToDto),
    };

    public static TitleBlock BlockFromDto(TitleBlockDto b) => new()
    {
        Id = b.Id,
        Description = b.Description ?? string.Empty,
        WidthMm = b.WidthMm,
        HeightMm = b.HeightMm,
        Elements = Map.List(b.Elements, ElementFromDto),
        OwnFields = Map.List(b.OwnFields, FieldFromDto),
    };

    private static FrameFieldDto FieldToDto(FrameField f) => new()
    {
        Key = f.Key,
        Names = Map.Strings(f.Names),
        Owner = Map.Value(f.Owner, FieldOwner.Page),
        Kind = Map.Value(f.Kind, FrameFieldKind.Text),
        Choices = Map.List(f.Choices, c => c),
    };

    private static FrameField FieldFromDto(FrameFieldDto f) => new()
    {
        Key = f.Key,
        Names = Map.Strings(f.Names),
        Owner = f.Owner ?? FieldOwner.Page,
        Kind = f.Kind ?? FrameFieldKind.Text,
        Choices = Map.List(f.Choices, c => c),
    };

    public static FrameElementDto ElementToDto(FrameElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var dto = KindToDto(element);
        dto.Locked = Map.Flag(element.Locked);
        return dto;
    }

    public static FrameElement ElementFromDto(FrameElementDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return KindFromDto(dto) with { Locked = dto.Locked ?? false };
    }

    private static FrameElementDto KindToDto(FrameElement element) => element switch
    {
        LineElement line => new LineElementDto { Id = line.Id, X1 = line.X1, Y1 = line.Y1, X2 = line.X2, Y2 = line.Y2, Pen = PenToDto(line.Pen) },
        RectangleElement rectangle => new RectangleElementDto
        {
            Id = rectangle.Id,
            X = rectangle.X,
            Y = rectangle.Y,
            Width = rectangle.Width,
            Height = rectangle.Height,
            Pen = PenToDto(rectangle.Pen),
            Filled = Map.Flag(rectangle.Filled),
        },
        TextElement text => new TextElementDto
        {
            Id = text.Id,
            X = text.X,
            Y = text.Y,
            Text = Map.Text(text.Text),
            Anchor = Map.Value(text.Anchor, TextDefault.Anchor),
            HeightMm = Map.Number(text.HeightMm, TextDefault.HeightMm),
            RotationDeg = Map.Number(text.RotationDeg, TextDefault.RotationDeg),
            MaxWidthMm = Map.Number(text.MaxWidthMm, TextDefault.MaxWidthMm),
            Role = Map.Value(text.Role, TextDefault.Role),
        },
        PolylineElement polyline => new PolylineElementDto
        {
            Id = polyline.Id,
            Points = [.. polyline.Points.Select(p => new PointDto { X = p.X, Y = p.Y })],
            Closed = Map.Flag(polyline.Closed),
            Filled = Map.Flag(polyline.Filled),
            Pen = PenToDto(polyline.Pen),
        },
        CircleElement circle => new CircleElementDto
        {
            Id = circle.Id,
            X = circle.X,
            Y = circle.Y,
            Radius = circle.Radius,
            Filled = Map.Flag(circle.Filled),
            Pen = PenToDto(circle.Pen),
        },
        ArcElement arc => new ArcElementDto
        {
            Id = arc.Id,
            X = arc.X,
            Y = arc.Y,
            Radius = arc.Radius,
            StartDeg = Map.Number(arc.StartDeg, 0),
            SweepDeg = arc.SweepDeg,
            Pen = PenToDto(arc.Pen),
        },
        _ => throw new NotSupportedException($"No file form for the frame element {element.GetType().Name}."),
    };

    private static FrameElement KindFromDto(FrameElementDto dto) => dto switch
    {
        LineElementDto line => new LineElement { Id = line.Id, X1 = line.X1, Y1 = line.Y1, X2 = line.X2, Y2 = line.Y2, Pen = PenFromDto(line.Pen) },
        RectangleElementDto rectangle => new RectangleElement
        {
            Id = rectangle.Id,
            X = rectangle.X,
            Y = rectangle.Y,
            Width = rectangle.Width,
            Height = rectangle.Height,
            Pen = PenFromDto(rectangle.Pen),
            Filled = rectangle.Filled ?? false,
        },
        TextElementDto text => new TextElement
        {
            Id = text.Id,
            X = text.X,
            Y = text.Y,
            Text = text.Text ?? string.Empty,
            Anchor = text.Anchor ?? TextDefault.Anchor,
            HeightMm = text.HeightMm ?? TextDefault.HeightMm,
            RotationDeg = text.RotationDeg ?? TextDefault.RotationDeg,
            MaxWidthMm = text.MaxWidthMm ?? TextDefault.MaxWidthMm,
            Role = text.Role ?? TextDefault.Role,
        },
        PolylineElementDto polyline => new PolylineElement
        {
            Id = polyline.Id,
            Points = [.. (polyline.Points ?? []).Select(p => new Point2(p.X, p.Y))],
            Closed = polyline.Closed ?? false,
            Filled = polyline.Filled ?? false,
            Pen = PenFromDto(polyline.Pen),
        },
        CircleElementDto circle => new CircleElement
        {
            Id = circle.Id,
            X = circle.X,
            Y = circle.Y,
            Radius = circle.Radius,
            Filled = circle.Filled ?? false,
            Pen = PenFromDto(circle.Pen),
        },
        ArcElementDto arc => new ArcElement
        {
            Id = arc.Id,
            X = arc.X,
            Y = arc.Y,
            Radius = arc.Radius,
            StartDeg = arc.StartDeg ?? 0,
            SweepDeg = arc.SweepDeg,
            Pen = PenFromDto(arc.Pen),
        },
        _ => throw new NotSupportedException($"No frame element for the file form {dto?.GetType().Name ?? "null"}."),
    };

    private static PenDto? PenToDto(FramePen pen) =>
        pen == FramePen.Medium ? null : new PenDto { WidthMm = Map.Number(pen.WidthMm, FramePen.Medium.WidthMm), Role = Map.Value(pen.Role, FramePen.Medium.Role) };

    private static FramePen PenFromDto(PenDto? dto) =>
        dto is null ? FramePen.Medium : new FramePen { WidthMm = dto.WidthMm ?? FramePen.Medium.WidthMm, Role = dto.Role ?? FramePen.Medium.Role };
}
