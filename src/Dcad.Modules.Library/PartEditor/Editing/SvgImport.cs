// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>What an SVG import read: the shapes in millimetres, how many elements were skipped, or why nothing was.</summary>
public sealed record SvgImportResult(IReadOnlyList<Primitive> Shapes, int Skipped, string? Error);

/// <summary>
/// SD-10 Import SVG: one file of at most 1 MB, read as XML with DTD processing prohibited and no resolver (no entity
/// expansion, nothing fetched). Its <c>line</c>, <c>polyline</c>, <c>polygon</c>, <c>rect</c>, <c>circle</c>,
/// <c>ellipse</c> and <c>path</c> elements become primitives; an element with a <c>transform</c> is skipped and counted;
/// styles, text, images and scripts are ignored. The drawing is scaled uniformly to <c>heightMm</c>, Y flipped, its
/// lower left at the origin.
/// </summary>
public static class SvgImport
{
    public const int MaxBytes = 1024 * 1024;

    private static readonly HashSet<string> Shapes = new(StringComparer.Ordinal) { "line", "polyline", "polygon", "rect", "circle", "ellipse", "path" };

    // Not drawn where they stand (definitions, masks, markers…): their shapes are not imported.
    private static readonly HashSet<string> Hidden = new(StringComparer.Ordinal) { "defs", "clipPath", "mask", "pattern", "marker", "symbol" };

    public static SvgImportResult Read(byte[] bytes, double heightMm)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length > MaxBytes)
        {
            return new SvgImportResult([], 0, LibraryStrings.SvgTooLarge);
        }

        XDocument document;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersFromEntities = 0 };
            using var stream = new MemoryStream(bytes);
            using var reader = XmlReader.Create(stream, settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return new SvgImportResult([], 0, LibraryStrings.SvgInvalid);
        }

        if (document.Root?.Name.LocalName != "svg")
        {
            return new SvgImportResult([], 0, LibraryStrings.SvgInvalid);
        }

        var raw = new List<Primitive>();
        var skipped = 0;
        foreach (var element in document.Root.Descendants().Where(e => Shapes.Contains(e.Name.LocalName)))
        {
            if (element.Ancestors().Any(a => Hidden.Contains(a.Name.LocalName)))
            {
                continue;
            }

            if (element.Attribute("transform") is not null || Shape(element) is not { } shape)
            {
                skipped++;
                continue;
            }

            raw.Add(shape);
        }

        if (raw.Count == 0)
        {
            return new SvgImportResult([], skipped, LibraryStrings.Format(LibraryStrings.SvgNothing, skipped));
        }

        var points = raw.SelectMany(PrimitiveGeometry.PointsOf).ToList();
        var (minX, maxX, minY, maxY) = (points.Min(p => p.X), points.Max(p => p.X), points.Min(p => p.Y), points.Max(p => p.Y));
        var extent = maxY - minY > 0 ? maxY - minY : maxX - minX;
        var scale = extent > 0 && heightMm > 0 ? heightMm / extent : 1;
        Point2 Map(Point2 p) => new(Math.Round((p.X - minX) * scale, 4), Math.Round((maxY - p.Y) * scale, 4));
        return new SvgImportResult([.. raw.Select(s => Scaled(s, Map, scale))], skipped, null);
    }

    private static Primitive Scaled(Primitive shape, Func<Point2, Point2> map, double scale) => shape switch
    {
        CirclePrimitive c => new CirclePrimitive(map(c.Center), c.Radius * scale),
        EllipsePrimitive e => new EllipsePrimitive(map(e.Center), e.RadiusX * scale, e.RadiusY * scale),
        PathPrimitive p => new PathPrimitive(PathGeometry.Transform(p.Data, map, scale, flips: true) ?? p.Data),
        _ => PrimitiveGeometry.Map(shape, map),
    };

    /// <summary>The element in SVG units (Y down); null when it lacks what it needs.</summary>
    private static Primitive? Shape(XElement e)
    {
        double? N(string name) => Number(e.Attribute(name)?.Value);
        switch (e.Name.LocalName)
        {
            case "line":
                return new LinePrimitive(new Point2(N("x1") ?? 0, N("y1") ?? 0), new Point2(N("x2") ?? 0, N("y2") ?? 0));
            case "polyline":
            case "polygon":
                var list = (e.Attribute("points")?.Value ?? string.Empty).Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(Number).ToList();
                if (list.Count < 4 || list.Any(n => n is null))
                {
                    return null;
                }

                var vertices = Enumerable.Range(0, list.Count / 2).Select(i => new Point2(list[2 * i]!.Value, list[(2 * i) + 1]!.Value)).ToList();
                return new PolylinePrimitive([.. vertices], e.Name.LocalName == "polygon");
            case "rect":
                return N("width") is > 0 and var w && N("height") is > 0 and var h
                    ? new RectanglePrimitive(new Point2(N("x") ?? 0, N("y") ?? 0), new Point2((N("x") ?? 0) + w, (N("y") ?? 0) + h))
                    : null;
            case "circle":
                return N("r") is > 0 and var r ? new CirclePrimitive(new Point2(N("cx") ?? 0, N("cy") ?? 0), r) : null;
            case "ellipse":
                return N("rx") is > 0 and var rx && N("ry") is > 0 and var ry
                    ? new EllipsePrimitive(new Point2(N("cx") ?? 0, N("cy") ?? 0), rx, ry)
                    : null;
            default:
                return e.Attribute("d")?.Value is { } d && PathGeometry.Parse(d) is not null ? new PathPrimitive(d) : null;
        }
    }

    /// <summary>A length in user units (a trailing <c>px</c> is dropped; other units are not read).</summary>
    private static double? Number(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var value = text.Trim();
        if (value.EndsWith("px", StringComparison.Ordinal))
        {
            value = value[..^2];
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}
