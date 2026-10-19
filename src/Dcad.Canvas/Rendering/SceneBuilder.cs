// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>Builds a <see cref="Scene"/> of one sheet's entities. See docs/03-architecture.md section 4.</summary>
public static class SceneBuilder
{
    private static readonly ISymbolGenerator DefaultGenerator = new DefaultSymbolGenerator();

    public static Scene Build(
        Sheet sheet,
        ProjectDocument document,
        IPartCatalog catalog,
        ISymbolGenerator? symbolGenerator = null,
        IEnumerable<RenderItem>? extraItems = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var generator = symbolGenerator ?? DefaultGenerator;

        var items = new List<RenderItem>();
        var pinWorldPositions = new Dictionary<(SymbolInstanceId Symbol, LocalPinRef Pin), Point2>();

        foreach (var (_, symbol) in sheet.Symbols)
        {
            BuildSymbol(symbol, document, catalog, generator, items, pinWorldPositions);
        }

        foreach (var (_, graphic) in sheet.WireGraphics)
        {
            BuildWire(graphic, pinWorldPositions, items);
        }

        foreach (var (_, label) in sheet.Labels)
        {
            items.Add(new LabelRenderItem
            {
                Owner = RenderOwner.Of(label.Id),
                Bounds = PointBounds(label.Position),
                Position = label.Position,
                Text = label.SignalName,
            });
        }

        foreach (var (_, text) in sheet.Texts)
        {
            items.Add(new TextRenderItem
            {
                Owner = RenderOwner.Of(text.Id),
                Bounds = TextBounds(text.Position, text.Text, text.HeightMm),
                Position = text.Position,
                Text = text.Text,
                HeightMm = text.HeightMm,
            });
        }

        if (extraItems is not null)
        {
            items.AddRange(extraItems);
        }

        return new Scene(items);
    }

    /// <summary>
    /// Rebuilds only the sheets affected by <paramref name="changes"/> (the sheet itself, or a device/local-part
    /// used by one of its symbols); every other sheet's previous <see cref="Scene"/> is reused unchanged.
    /// The result always equals a full rebuild of <paramref name="after"/> (correctness first).
    /// </summary>
    public static IReadOnlyDictionary<SheetId, Scene> BuildIncremental(
        ProjectDocument after,
        ChangeSet changes,
        IReadOnlyDictionary<SheetId, Scene> previous,
        IPartCatalog catalog,
        ISymbolGenerator? symbolGenerator = null)
    {
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(catalog);

        var changedDevices = new HashSet<DeviceId>();
        changedDevices.UnionWith(changes.Devices.Added);
        changedDevices.UnionWith(changes.Devices.Removed);
        changedDevices.UnionWith(changes.Devices.Modified);

        var changedParts = new HashSet<PartId>();
        changedParts.UnionWith(changes.LocalParts.Added);
        changedParts.UnionWith(changes.LocalParts.Removed);
        changedParts.UnionWith(changes.LocalParts.Modified);

        var addedOrModifiedSheets = new HashSet<SheetId>(changes.Sheets.Added);
        addedOrModifiedSheets.UnionWith(changes.Sheets.Modified);

        var result = new Dictionary<SheetId, Scene>();
        foreach (var (sheetId, sheet) in after.Sheets)
        {
            var affected = addedOrModifiedSheets.Contains(sheetId)
                || sheet.Symbols.Values.Any(s => changedDevices.Contains(s.DeviceId)
                    || (after.Devices.TryGetValue(s.DeviceId, out var device) && changedParts.Contains(device.PartId)));

            result[sheetId] = !affected && previous.TryGetValue(sheetId, out var reused)
                ? reused
                : Build(sheet, after, catalog, symbolGenerator);
        }

        return result;
    }

    private static void BuildSymbol(
        SymbolInstance symbol,
        ProjectDocument document,
        IPartCatalog catalog,
        ISymbolGenerator generator,
        List<RenderItem> items,
        Dictionary<(SymbolInstanceId, LocalPinRef), Point2> pinWorldPositions)
    {
        if (!document.Devices.TryGetValue(symbol.DeviceId, out var device)
            || !PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return;
        }

        var pins = symbol.PinSubset.Count > 0
            ? symbol.PinSubset
            : ValueList.From(PartPins.Enumerate(part, device.DynamicPinCount));

        var symbolDef = symbol.SymbolId is { } symbolId ? part.FindSymbol(symbolId) : null;
        symbolDef ??= generator.Generate(pins);

        var localBounds = LocalBounds(symbolDef);
        var worldBounds = TransformBounds(localBounds, symbol);

        items.Add(new SymbolRefRenderItem
        {
            Owner = RenderOwner.Of(symbol.Id),
            Bounds = worldBounds,
            Symbol = symbolDef,
            Position = symbol.Position,
            Rotation = symbol.Rotation,
            Mirrored = symbol.Mirrored,
        });

        foreach (var anchor in symbolDef.PinAnchors)
        {
            var world = Transform(anchor.Position, symbol);
            pinWorldPositions[(symbol.Id, anchor.Pin)] = world;
            items.Add(new PinMarkerRenderItem
            {
                Owner = RenderOwner.Of(symbol.Id),
                Bounds = PointBounds(world),
                Pin = anchor.Pin,
                Position = world,
            });
        }
    }

    private static void BuildWire(
        WireGraphic graphic,
        Dictionary<(SymbolInstanceId, LocalPinRef), Point2> pinWorldPositions,
        List<RenderItem> items)
    {
        if (!TryAnchorPoint(graphic.Start, pinWorldPositions, out var start)
            || !TryAnchorPoint(graphic.End, pinWorldPositions, out var end))
        {
            return;
        }

        var points = new List<Point2> { start };
        points.AddRange(graphic.Vertices);
        points.Add(end);

        items.Add(new WireRenderItem
        {
            Owner = RenderOwner.Of(graphic.WireId),
            Bounds = PointsBounds(points),
            Points = ValueList.From(points),
        });

        if (graphic.Start is OffSheetAnchor startOffSheet)
        {
            items.Add(new OffSheetMarkerRenderItem
            {
                Owner = RenderOwner.Of(graphic.Id),
                Bounds = PointBounds(startOffSheet.Position),
                Position = startOffSheet.Position,
                Direction = startOffSheet.Direction,
            });
        }

        if (graphic.End is OffSheetAnchor endOffSheet)
        {
            items.Add(new OffSheetMarkerRenderItem
            {
                Owner = RenderOwner.Of(graphic.Id),
                Bounds = PointBounds(endOffSheet.Position),
                Position = endOffSheet.Position,
                Direction = endOffSheet.Direction,
            });
        }
    }

    private static bool TryAnchorPoint(
        GraphicAnchor anchor,
        Dictionary<(SymbolInstanceId, LocalPinRef), Point2> pinWorldPositions,
        out Point2 point)
    {
        switch (anchor)
        {
            case OffSheetAnchor offSheet:
                point = offSheet.Position;
                return true;
            case PinGraphicAnchor pin when pinWorldPositions.TryGetValue((pin.Symbol, pin.Pin), out var world):
                point = world;
                return true;
            default:
                point = default;
                return false;
        }
    }

    private static Point2 Transform(Point2 local, SymbolInstance symbol)
    {
        var p = symbol.Mirrored ? new Point2(-local.X, local.Y) : local;
        p = p.Rotate(symbol.Rotation);
        return p + symbol.Position;
    }

    private static Rect2 TransformBounds(Rect2 local, SymbolInstance symbol)
    {
        var a = Transform(new Point2(local.MinX, local.MinY), symbol);
        var b = Transform(new Point2(local.MaxX, local.MaxY), symbol);
        return Rect2.FromCorners(a, b);
    }

    private static Rect2 LocalBounds(SymbolDef symbolDef)
    {
        Rect2? bounds = null;
        foreach (var primitive in symbolDef.Graphics)
        {
            var box = PrimitiveBounds(primitive);
            bounds = bounds is { } existing ? existing.Union(box) : box;
        }

        foreach (var anchor in symbolDef.PinAnchors)
        {
            var box = PointBounds(anchor.Position);
            bounds = bounds is { } existing ? existing.Union(box) : box;
        }

        return bounds ?? new Rect2(0, 0, 0, 0);
    }

    private static Rect2 PrimitiveBounds(Primitive primitive) => primitive switch
    {
        LinePrimitive line => Rect2.FromCorners(line.From, line.To),
        PolylinePrimitive polyline => PointsBounds(polyline.Points),
        ArcPrimitive arc => new Rect2(arc.Center.X - arc.Radius, arc.Center.Y - arc.Radius, arc.Center.X + arc.Radius, arc.Center.Y + arc.Radius),
        CirclePrimitive circle => new Rect2(circle.Center.X - circle.Radius, circle.Center.Y - circle.Radius, circle.Center.X + circle.Radius, circle.Center.Y + circle.Radius),
        RectanglePrimitive rect => Rect2.FromCorners(rect.Corner1, rect.Corner2),
        TextPrimitive text => TextBounds(text.Position, text.Text, text.HeightMm),
        _ => throw new NotSupportedException($"Unknown primitive type: {primitive.GetType()}"),
    };

    private static Rect2 PointBounds(Point2 point) => new(point.X, point.Y, point.X, point.Y);

    private static Rect2 PointsBounds(IReadOnlyList<Point2> points)
    {
        var bounds = PointBounds(points[0]);
        for (var i = 1; i < points.Count; i++)
        {
            bounds = bounds.Union(PointBounds(points[i]));
        }

        return bounds;
    }

    private static Rect2 TextBounds(Point2 position, string text, double heightMm)
    {
        // Monospace-ish width estimate; exact glyph metrics are a rendering (Skia) concern, not a layout one.
        var width = Math.Max(1, text.Length) * heightMm * 0.6;
        return new Rect2(position.X, position.Y, position.X + width, position.Y + heightMm);
    }
}
