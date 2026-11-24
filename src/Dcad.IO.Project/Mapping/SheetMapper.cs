// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Library;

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
        Kind = s.Kind == SheetKind.Schematic ? null : s.Kind.ToString().ToLowerInvariant(),
        Harness = s.HarnessId?.Value,
        Title = Map.Text(s.Title),
        PlotFrame = s.PlotFrameId,
        TitleBlock = Map.Strings(s.TitleBlock),
        Symbols = Map.List(s.Symbols.Values, y => new SymbolDto
        {
            Id = y.Id.Value,
            Device = y.DeviceId.Value,
            Symbol = y.SymbolId,
            Pins = Map.List(y.PinSubset, Map.Pin),
            Library = y.Library,
            Binding = Map.List(
                y.Binding.OrderBy(e => e.Key, StringComparer.Ordinal),
                e => new SymbolMapPinDto { SymbolPin = e.Key, Port = e.Value.Port, Pin = e.Value.Pin }),
            Position = Map.Point(y.Position),
            Rotation = Map.Value(Map.Degrees(y.Rotation), 0),
            Mirrored = Map.Flag(y.Mirrored),
            Texts = y.Texts.Count == 0
                ? null
                : y.Texts.OrderBy(t => t.Key, StringComparer.Ordinal).ToDictionary(
                    t => t.Key,
                    t => new SymbolTextDto
                    {
                        Shown = t.Value.Shown,
                        At = t.Value.At is { } at ? Map.Point(at) : null,
                        Rotation = Map.Value(Map.Degrees(t.Value.Rotation), 0),
                        Style = Map.Style(t.Value.Style),
                    }),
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
            Rotation = Map.Value(Map.Degrees(l.Rotation), 0),
            HeightMm = Map.Number(l.HeightMm, 2.5),
            Ext = Map.Ext(l.Ext),
        }),
        Texts = Map.List(s.Texts.Values, t => new TextDto
        {
            Id = t.Id.Value,
            Text = t.Text,
            Position = Map.Point(t.Position),
            HeightMm = Map.Number(t.HeightMm, DefaultText.HeightMm),
            Rotation = Map.Value(Map.Degrees(t.Rotation), 0),
            HAlign = t.HAlign == DefaultText.HAlign ? null : t.HAlign,
            VAlign = t.VAlign == DefaultText.VAlign ? null : t.VAlign,
            Bold = Map.Flag(t.Bold),
            Italic = Map.Flag(t.Italic),
            Framed = Map.Flag(t.Framed),
            Ext = Map.Ext(t.Ext),
        }),
        Graphics = Map.List(s.Graphics.Values, g => new GraphicDto
        {
            Id = g.Id.Value,
            Primitive = Map.Primitive(g.Primitive),
            AssetHash = g.AssetHash,
            Ext = Map.Ext(g.Ext),
        }),
        Ext = Map.Ext(s.Ext),
    };

    public static Sheet FromDto(SheetFileDto s) => new()
    {
        Id = new SheetId(s.Id),
        Number = s.Number,
        Kind = ParseKind(s.Kind),
        HarnessId = s.Harness is { } hid ? new HarnessId(hid) : null,
        Title = s.Title ?? string.Empty,
        PlotFrameId = s.PlotFrame,
        TitleBlock = Map.Strings(s.TitleBlock),
        Symbols = Map.Index(
            (s.Symbols ?? []).Select(y => new SymbolInstance
            {
                Id = new SymbolInstanceId(y.Id),
                DeviceId = new DeviceId(y.Device),
                SymbolId = y.Symbol,
                PinSubset = Map.List(y.Pins, Map.Pin),
                Library = y.Library,
                Binding = Map.Dictionary(
                    (y.Binding ?? []).Select(e => new KeyValuePair<string, LocalPinRef>(e.SymbolPin, new LocalPinRef(e.Port, e.Pin))),
                    "symbol pin"),
                Position = Map.Point(y.Position),
                Rotation = Map.Rotation(y.Rotation),
                Mirrored = y.Mirrored ?? false,
                Texts = ValueDictionary.Create((y.Texts ?? []).Select(t => new KeyValuePair<string, SymbolText>(
                    t.Key,
                    new SymbolText { Shown = t.Value.Shown, At = t.Value.At is { } at ? Map.Point(at) : null, Rotation = t.Value.Rotation is { } degrees ? Map.Rotation(degrees) : t.Value.Vertical == true ? Rotation.R90 : Rotation.R0, Style = Map.Style(t.Value.Style) }))
                    .Where(t => !t.Value.IsDefault)),
                Ext = Map.Ext(y.Ext),
            }.WithLegacyTexts()),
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
                Rotation = Map.Rotation(l.Rotation),
                HeightMm = l.HeightMm ?? 2.5,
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
                Rotation = Map.Rotation(t.Rotation),
                HAlign = t.HAlign ?? DefaultText.HAlign,
                VAlign = t.VAlign ?? DefaultText.VAlign,
                Bold = t.Bold ?? false,
                Italic = t.Italic ?? false,
                Framed = t.Framed ?? false,
                Ext = Map.Ext(t.Ext),
            }),
            t => t.Id,
            "text id"),
        Graphics = Map.Index(
            (s.Graphics ?? []).Select(g => new SheetGraphic
            {
                Id = new SheetGraphicId(g.Id),
                Primitive = Map.Primitive(g.Primitive),
                AssetHash = g.AssetHash,
                Ext = Map.Ext(g.Ext),
            }),
            g => g.Id,
            "sheet graphic id"),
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

    private static SheetKind ParseKind(string? kind) => kind?.ToLowerInvariant() switch
    {
        "overview" => SheetKind.Overview,
        "cover" => SheetKind.Cover,
        "contents" => SheetKind.Contents,
        "graphic" => SheetKind.Graphic,
        "formboard" => SheetKind.Formboard,
        _ => SheetKind.Schematic,
    };
}
