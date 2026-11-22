// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;

namespace Dcad.IO.Project.Mapping;

/// <summary>
/// Shared mapping helpers. Writing omits values equal to the model default (null in the DTO); reading maps a
/// missing value back to that default. Defaults are therefore part of the file format: changing one needs a
/// format version bump and a migration.
/// </summary>
internal static class Map
{
    public static string? Text(string value) => value.Length == 0 ? null : value;

    public static bool? Flag(bool value) => value ? true : null;

    /// <summary>CR-21: a text style written; null when it says nothing.</summary>
    public static TextStyleDto? Style(Dcad.Core.Model.TextStyle? style) => style is null || style.IsEmpty ? null : new TextStyleDto
    {
        Height = style.HeightMm,
        Font = style.Font,
        Color = style.Color is { } rgb ? Dcad.Core.Model.TextStyle.ColorText(rgb) : null,
        Bold = style.Bold,
        Italic = style.Italic,
        Frame = style.Frame,
        Mask = style.Mask,
    };

    /// <summary>CR-21: a text style read; a height out of range or a colour that is not "#RRGGBB" is left out (the level above
    /// decides it), never a load failure.</summary>
    public static Dcad.Core.Model.TextStyle? Style(TextStyleDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        var style = new Dcad.Core.Model.TextStyle
        {
            HeightMm = dto.Height is { } h && h >= Dcad.Core.Model.TextStyle.MinHeightMm && h <= Dcad.Core.Model.TextStyle.MaxHeightMm ? h : null,
            Font = string.IsNullOrWhiteSpace(dto.Font) ? null : dto.Font,
            Color = Dcad.Core.Model.TextStyle.TryParseColor(dto.Color, out var rgb) ? rgb : null,
            Bold = dto.Bold,
            Italic = dto.Italic,
            Frame = dto.Frame,
            Mask = dto.Mask,
        };
        return style.IsEmpty ? null : style;
    }

    /// <summary>CR-21: text styles by key, written in key order; null when there are none.</summary>
    public static SortedDictionary<string, TextStyleDto>? Styles(Dcad.Core.Collections.ValueDictionary<string, Dcad.Core.Model.TextStyle> styles)
    {
        var written = styles.Where(s => !s.Value.IsEmpty).ToList();
        return written.Count == 0 ? null : new SortedDictionary<string, TextStyleDto>(written.ToDictionary(s => s.Key, s => Style(s.Value)!), StringComparer.Ordinal);
    }

    public static Dcad.Core.Collections.ValueDictionary<string, Dcad.Core.Model.TextStyle> Styles(IDictionary<string, TextStyleDto>? styles) =>
        Dcad.Core.Collections.ValueDictionary.Create((styles ?? new Dictionary<string, TextStyleDto>())
            .Select(s => (s.Key, Style: Style(s.Value)))
            .Where(s => s.Style is not null)
            .Select(s => new KeyValuePair<string, Dcad.Core.Model.TextStyle>(s.Key, s.Style!)));

    public static T? Value<T>(T value, T @default)
        where T : struct =>
        EqualityComparer<T>.Default.Equals(value, @default) ? null : value;

    /// <summary>Omits a number that is written equal to its default (compared after rounding).</summary>
    public static double? Number(double value, double @default) =>
        RoundedDoubleConverter.Round(value).Equals(RoundedDoubleConverter.Round(@default)) ? null : value;

    public static List<TOut>? List<TIn, TOut>(IEnumerable<TIn> items, Func<TIn, TOut> map)
    {
        var list = items.Select(map).ToList();
        return list.Count == 0 ? null : list;
    }

    public static PartIdList? Parts(IEnumerable<PartId> ids)
    {
        var list = new PartIdList();
        list.AddRange(ids);
        return list.Count == 0 ? null : list;
    }

    public static SortedDictionary<string, string>? Strings(ValueDictionary<string, string> map) =>
        map.Count == 0 ? null : new SortedDictionary<string, string>(map.ToDictionary(), StringComparer.Ordinal);

    public static ValueDictionary<string, string> Strings(SortedDictionary<string, string>? map) =>
        map is null ? ValueDictionary<string, string>.Empty : ValueDictionary.Create(map);

    public static ValueList<T> List<TIn, T>(List<TIn>? items, Func<TIn, T> map) =>
        items is null ? ValueList<T>.Empty : ValueList.From(items.Select(map));

    public static ValueList<PartId> Parts(PartIdList? ids) => ids is null ? ValueList<PartId>.Empty : ValueList.From(ids);

    /// <summary>Builds a dictionary from file items, reporting duplicate keys as format errors.</summary>
    public static ValueDictionary<TKey, TValue> Index<TKey, TValue>(IEnumerable<TValue> items, Func<TValue, TKey> key, string what)
        where TKey : notnull =>
        Dictionary(items.Select(i => new KeyValuePair<TKey, TValue>(key(i), i)), what);

    /// <summary>Builds a dictionary from key/value pairs, reporting duplicate keys as format errors.</summary>
    public static ValueDictionary<TKey, TValue> Dictionary<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> pairs, string what)
        where TKey : notnull
    {
        var list = pairs.ToList();
        var seen = new HashSet<TKey>();
        foreach (var pair in list.Where(p => !seen.Add(p.Key)))
        {
            throw new InvalidDataException($"Duplicate {what} '{pair.Key}'.");
        }

        return ValueDictionary.Create(list);
    }

    public static PointDto Point(Point2 point) => new() { X = point.X, Y = point.Y };

    public static Point2 Point(PointDto point) => new(point.X, point.Y);

    public static LocalPinDto Pin(LocalPinRef pin) => new() { Port = pin.Port, Pin = pin.Pin };

    public static LocalPinRef Pin(LocalPinDto pin) => new(pin.Port, pin.Pin);

    public static PinRefDto Pin(PinRef pin) => new() { Device = pin.Device.Value, Port = pin.Port, Pin = pin.Pin };

    public static PinRef Pin(PinRefDto pin) => new(new DeviceId(pin.Device), pin.Port, pin.Pin);

    public static string Rgb(uint rgb) => "#" + rgb.ToString("X6", CultureInfo.InvariantCulture);

    public static uint Rgb(string text) =>
        text.Length == 7 && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb)
            ? rgb
            : throw new InvalidDataException($"Color '{text}' is not '#RRGGBB'.");

    public static int Degrees(Rotation rotation) => rotation.ToDegrees();

    public static Rotation Rotation(int? degrees) => degrees switch
    {
        null or 0 => Core.Rotation.R0,
        90 => Core.Rotation.R90,
        180 => Core.Rotation.R180,
        270 => Core.Rotation.R270,
        _ => throw new InvalidDataException($"Rotation must be 0, 90, 180 or 270 degrees, not {degrees}."),
    };

    public static ExtDto? Ext(ValueDictionary<string, string> ext)
    {
        if (ext.Count == 0)
        {
            return null;
        }

        var dto = new ExtDto();
        foreach (var (key, json) in ext)
        {
            dto[key] = Element(json);
        }

        return dto;
    }

    public static ValueDictionary<string, string> Ext(ExtDto? dto) =>
        dto is null
            ? ValueDictionary<string, string>.Empty
            : ValueDictionary.Create(dto.Select(e => new KeyValuePair<string, string>(e.Key, Normalize(e.Value))));

    public static JsonElement Element(string json)
    {
        using var document = JsonDocument.Parse(json, DcadJson.DocumentOptions);
        return document.RootElement.Clone();
    }

    public static string Normalize(JsonElement element) =>
        DcadJson.Normalize(JsonNode.Parse(element.GetRawText(), DcadJson.NodeOptions, DcadJson.DocumentOptions));

    public static PrimitiveDto Primitive(Primitive primitive)
    {
        PrimitiveDto dto = primitive switch
        {
            LinePrimitive p => new LineDto { From = Point(p.From), To = Point(p.To) },
            PolylinePrimitive p => new PolylineDto { Points = p.Points.Select(Point).ToList(), Closed = Flag(p.Closed) },
            ArcPrimitive p => new ArcDto { Center = Point(p.Center), Radius = p.Radius, StartAngleDeg = p.StartAngleDeg, SweepAngleDeg = p.SweepAngleDeg },
            CirclePrimitive p => new CircleDto { Center = Point(p.Center), Radius = p.Radius },
            RectanglePrimitive p => new RectangleDto { Corner1 = Point(p.Corner1), Corner2 = Point(p.Corner2) },
            TextPrimitive p => new TextPrimitiveDto
            {
                Position = Point(p.Position),
                Text = p.Text,
                HeightMm = p.HeightMm,
                HAlign = p.HAlign == HorizontalAlign.Left ? null : p.HAlign,
                VAlign = p.VAlign == VerticalAlign.Baseline ? null : p.VAlign,
                Rotation = p.Rotation == Core.Rotation.R0 ? null : Degrees(p.Rotation),
            },
            PathPrimitive p => new PathDto { Data = p.Data },
            EllipsePrimitive p => new EllipseDto { Center = Point(p.Center), RadiusX = p.RadiusX, RadiusY = p.RadiusY },
            _ => throw new NotSupportedException($"Unknown primitive {primitive.GetType().Name}."),
        };

        if (primitive.Style is { } style)
        {
            dto.Style = Style(style);
        }

        dto.Pin = primitive.Pin;
        return dto;
    }

    public static Primitive Primitive(PrimitiveDto dto)
    {
        var primitive = dto switch
        {
            LineDto p => (Primitive)new LinePrimitive(Point(p.From), Point(p.To)),
            PolylineDto p => new PolylinePrimitive(ValueList.From(p.Points.Select(Point)), p.Closed ?? false),
            ArcDto p => new ArcPrimitive(Point(p.Center), p.Radius, p.StartAngleDeg, p.SweepAngleDeg),
            CircleDto p => new CirclePrimitive(Point(p.Center), p.Radius),
            RectangleDto p => new RectanglePrimitive(Point(p.Corner1), Point(p.Corner2)),
            TextPrimitiveDto p => new TextPrimitive(Point(p.Position), p.Text, p.HeightMm, p.HAlign ?? HorizontalAlign.Left, p.VAlign ?? VerticalAlign.Baseline, Rotation(p.Rotation)),
            PathDto p => new PathPrimitive(p.Data),
            EllipseDto p => new EllipsePrimitive(Point(p.Center), p.RadiusX, p.RadiusY),
            _ => throw new NotSupportedException($"Unknown primitive {dto.GetType().Name}."),
        };

        if (dto.Style is { } style)
        {
            primitive = primitive with { Style = Style(style) };
        }

        return dto.Pin is null ? primitive : primitive with { Pin = dto.Pin };
    }

    public static PrimitiveStyleDto? Style(PrimitiveStyle? style)
    {
        if (style is null)
        {
            return null;
        }

        return new PrimitiveStyleDto
        {
            Stroke = style.Stroke.HasValue ? Rgb(style.Stroke.Value) : null,
            StrokeWidthMm = style.StrokeWidthMm,
            Fill = style.Fill.HasValue ? Rgb(style.Fill.Value) : null,
            Dash = style.Dash,
        };
    }

    public static PrimitiveStyle? Style(PrimitiveStyleDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        return new PrimitiveStyle
        {
            Stroke = dto.Stroke is not null ? Rgb(dto.Stroke) : null,
            StrokeWidthMm = dto.StrokeWidthMm,
            Fill = dto.Fill is not null ? Rgb(dto.Fill) : null,
            Dash = dto.Dash,
        };
    }
}
