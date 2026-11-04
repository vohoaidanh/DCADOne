// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary><c>sheets/&lt;id&gt;.json</c> ↔ one sheet.</summary>
internal static class SheetMapper
{
    private static readonly TextNote DefaultText = new() { Id = default, Text = string.Empty };

    public static SheetFileDto ToDto(Sheet s) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Id = s.Id.Value,
        Number = s.Number,
        Title = Map.Text(s.Title),
        Template = s.TemplateId,
        TitleBlock = Map.Strings(s.TitleBlock),
        Symbols = Map.List(s.Symbols.Values, y => new SymbolDto
        {
            Id = y.Id.Value,
            Device = y.DeviceId.Value,
            Symbol = y.SymbolId,
            Pins = Map.List(y.PinSubset, Map.Pin),
            Position = Map.Point(y.Position),
            Rotation = Map.Value(Map.Degrees(y.Rotation), 0),
            Mirrored = Map.Flag(y.Mirrored),
            Ext = Map.Ext(y.Ext),
        }),
        WireGraphics = Map.List(s.WireGraphics.Values, g => new WireGraphicDto
        {
            Id = g.Id.Value,
            Wire = g.WireId.Value,
            Start = Anchor(g.Start),
            End = Anchor(g.End),
            Vertices = Map.List(g.Vertices, Map.Point),
            Routing = g.Routing == WireRouting.Manual && g.Vertices.Count == 0 ? WireRouting.Manual : null,
            Ext = Map.Ext(g.Ext),
        }),
        Labels = Map.List(s.Labels.Values, l => new LabelDto
        {
            Id = l.Id.Value,
            Signal = l.SignalName,
            Position = Map.Point(l.Position),
            Wire = l.AttachedWireId?.Value,
            Ext = Map.Ext(l.Ext),
        }),
        Texts = Map.List(s.Texts.Values, t => new TextDto
        {
            Id = t.Id.Value,
            Text = t.Text,
            Position = Map.Point(t.Position),
            HeightMm = Map.Number(t.HeightMm, DefaultText.HeightMm),
        }),
        Ext = Map.Ext(s.Ext),
    };

    public static Sheet FromDto(SheetFileDto s) => new()
    {
        Id = new SheetId(s.Id),
        Number = s.Number,
        Title = s.Title ?? string.Empty,
        TemplateId = s.Template,
        TitleBlock = Map.Strings(s.TitleBlock),
        Symbols = Map.Index(
            (s.Symbols ?? []).Select(y => new SymbolInstance
            {
                Id = new SymbolInstanceId(y.Id),
                DeviceId = new DeviceId(y.Device),
                SymbolId = y.Symbol,
                PinSubset = Map.List(y.Pins, Map.Pin),
                Position = Map.Point(y.Position),
                Rotation = Map.Rotation(y.Rotation),
                Mirrored = y.Mirrored ?? false,
                Ext = Map.Ext(y.Ext),
            }),
            y => y.Id,
            "symbol id"),
        WireGraphics = Map.Index(
            (s.WireGraphics ?? []).Select(g => new WireGraphic
            {
                Id = new WireGraphicId(g.Id),
                WireId = new WireId(g.Wire),
                Start = Anchor(g.Start),
                End = Anchor(g.End),
                Vertices = Map.List(g.Vertices, Map.Point),
                Routing = g.Routing ?? (g.Vertices is { Count: > 0 } ? WireRouting.Manual : WireRouting.Auto),
                Ext = Map.Ext(g.Ext),
            }),
            g => g.Id,
            "wire graphic id"),
        Labels = Map.Index(
            (s.Labels ?? []).Select(l => new SignalLabel
            {
                Id = new SignalLabelId(l.Id),
                SignalName = l.Signal,
                Position = Map.Point(l.Position),
                AttachedWireId = l.Wire is { } w ? new WireId(w) : null,
                Ext = Map.Ext(l.Ext),
            }),
            l => l.Id,
            "label id"),
        Texts = Map.Index(
            (s.Texts ?? []).Select(t => new TextNote
            {
                Id = new TextNoteId(t.Id),
                Text = t.Text,
                Position = Map.Point(t.Position),
                HeightMm = t.HeightMm ?? DefaultText.HeightMm,
            }),
            t => t.Id,
            "text id"),
        Ext = Map.Ext(s.Ext),
    };

    private static AnchorDto Anchor(GraphicAnchor anchor) => anchor switch
    {
        PinGraphicAnchor p => new PinAnchorDto { Symbol = p.Symbol.Value, Port = p.Pin.Port, Pin = p.Pin.Pin },
        OffSheetAnchor o => new OffSheetAnchorDto { Position = Map.Point(o.Position), Direction = o.Direction },
        _ => throw new NotSupportedException($"Unknown anchor {anchor.GetType().Name}."),
    };

    private static GraphicAnchor Anchor(AnchorDto anchor) => anchor switch
    {
        PinAnchorDto p => new PinGraphicAnchor(new SymbolInstanceId(p.Symbol), new LocalPinRef(p.Port, p.Pin)),
        OffSheetAnchorDto o => new OffSheetAnchor(Map.Point(o.Position), o.Direction),
        _ => throw new NotSupportedException($"Unknown anchor {anchor.GetType().Name}."),
    };
}
