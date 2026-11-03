// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;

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
        IEnumerable<RenderItem>? extraItems = null,
        CrossReferenceSet? crossReferences = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var generator = symbolGenerator ?? DefaultGenerator;

        var items = new List<RenderItem>();
        var pinWorldPositions = new Dictionary<(SymbolInstanceId Symbol, LocalPinRef Pin), Point2>();
        var symbols = new SymbolLookup(document, catalog);
        var connected = ConnectedPins(document);

        foreach (var (_, symbol) in sheet.Symbols)
        {
            BuildSymbol(symbol, document, catalog, symbols, generator, connected, items, pinWorldPositions);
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
                Bounds = TextBounds(label.Position, label.SignalName, DrawingStyle.NoteHeightMm),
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

        if (crossReferences is not null)
        {
            AddCrossReferences(sheet, crossReferences, items);
        }

        if (extraItems is not null)
        {
            items.AddRange(extraItems);
        }

        return new Scene(items);
    }

    private const double CrossReferenceHeightMm = DrawingStyle.CrossReferenceHeightMm;

    /// <summary>"sheet.zone" texts: beyond each off-sheet arrow (its target), and under each symbol of a device drawn more than once.</summary>
    private static void AddCrossReferences(Sheet sheet, CrossReferenceSet crossReferences, List<RenderItem> items)
    {
        foreach (var reference in crossReferences.OffSheetReferences.Where(r => r.Sheet == sheet.Id))
        {
            if (!sheet.WireGraphics.TryGetValue(reference.Graphic, out var graphic)
                || (reference.AtStart ? graphic.Start : graphic.End) is not OffSheetAnchor anchor)
            {
                continue;
            }

            var text = reference.Target?.ToString() ?? "?";
            var width = TextBounds(Point2.Origin, text, CrossReferenceHeightMm).Width;
            const double gap = 4; // past the 3 mm arrow
            var position = anchor.Direction switch
            {
                Direction.Left => new Point2(anchor.Position.X - gap - width, anchor.Position.Y - CrossReferenceHeightMm / 2),
                Direction.Up => new Point2(anchor.Position.X - width / 2, anchor.Position.Y + gap),
                Direction.Down => new Point2(anchor.Position.X - width / 2, anchor.Position.Y - gap - CrossReferenceHeightMm),
                _ => new Point2(anchor.Position.X + gap, anchor.Position.Y - CrossReferenceHeightMm / 2),
            };
            items.Add(CrossReferenceText(RenderOwner.Of(graphic.Id), position, text));
        }

        var symbolBounds = items.OfType<SymbolRefRenderItem>().GroupBy(i => i.Owner).ToDictionary(g => g.Key, g => g.First().Bounds);
        foreach (var reference in crossReferences.DeviceReferences.Where(r => r.Others.Count > 0 && sheet.Symbols.ContainsKey(r.SymbolInstance)))
        {
            var owner = RenderOwner.Of(reference.SymbolInstance);
            var below = symbolBounds.TryGetValue(owner, out var bounds)
                ? new Point2(bounds.MinX, bounds.MinY - CrossReferenceHeightMm - 1)
                : sheet.Symbols[reference.SymbolInstance].Position;
            items.Add(CrossReferenceText(owner, below, string.Join(", ", reference.Others)));
        }
    }

    private static CrossReferenceRenderItem CrossReferenceText(RenderOwner owner, Point2 position, string text) =>
        new()
        {
            Owner = owner,
            Bounds = TextBounds(position, text, CrossReferenceHeightMm),
            Position = position,
            Text = text,
            HeightMm = CrossReferenceHeightMm,
        };

    /// <summary>
    /// Rebuilds only the sheets affected by <paramref name="changes"/> (project data, the sheet itself, a device, local part or
    /// local library symbol used by one of its symbols, or a wire that frees or connects one of its pins); every other sheet's
    /// previous <see cref="Scene"/> is reused unchanged.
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

        var changedSymbols = new HashSet<SymbolRef>(changes.LocalSymbols.Added);
        changedSymbols.UnionWith(changes.LocalSymbols.Removed);
        changedSymbols.UnionWith(changes.LocalSymbols.Modified);
        if (changedSymbols.Count > 0)
        {
            foreach (var partId in after.Devices.Values.Select(d => d.PartId).Distinct())
            {
                if (PartResolver.TryResolve(after, catalog, partId, out var part) && SymbolResolver.References(after, part).Any(changedSymbols.Contains))
                {
                    changedParts.Add(partId);
                }
            }
        }

        var addedOrModifiedSheets = new HashSet<SheetId>(changes.Sheets.Added);
        addedOrModifiedSheets.UnionWith(changes.Sheets.Modified);

        var connected = changes.Wires.IsEmpty ? null : ConnectedPins(after);
        var result = new Dictionary<SheetId, Scene>();
        foreach (var (sheetId, sheet) in after.Sheets)
        {
            var affected = changes.ProjectChanged || addedOrModifiedSheets.Contains(sheetId)
                || sheet.Symbols.Values.Any(s => changedDevices.Contains(s.DeviceId)
                    || (after.Devices.TryGetValue(s.DeviceId, out var device) && changedParts.Contains(device.PartId)));

            result[sheetId] = !affected && previous.TryGetValue(sheetId, out var reused) && (connected is null || !PinStatesDiffer(reused, sheet, connected))
                ? reused
                : Build(sheet, after, catalog, symbolGenerator);
        }

        return result;
    }

    /// <summary>The pins a wire ends on, anywhere in the project, whichever sheet draws it.</summary>
    private static HashSet<PinRef> ConnectedPins(ProjectDocument document)
    {
        var connected = new HashSet<PinRef>(document.Wires.Count * 2);
        foreach (var wire in document.Wires.Values)
        {
            connected.Add(wire.A);
            connected.Add(wire.B);
        }

        return connected;
    }

    private static bool PinStatesDiffer(Scene scene, Sheet sheet, HashSet<PinRef> connected) =>
        scene.Items.OfType<PinMarkerRenderItem>().Any(pin =>
            sheet.Symbols.TryGetValue(new SymbolInstanceId(pin.Owner.Id), out var symbol)
            && connected.Contains(new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin)) != pin.Connected);

    private static void BuildSymbol(
        SymbolInstance symbol,
        ProjectDocument document,
        IPartCatalog catalog,
        SymbolLookup symbols,
        ISymbolGenerator generator,
        HashSet<PinRef> connected,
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

        var symbolDef = symbol.SymbolId is { } symbolId ? symbols.Find(part, symbolId) : null;
        symbolDef ??= generator.Generate(part, pins);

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
                Connected = connected.Contains(new PinRef(symbol.DeviceId, anchor.Pin.Port, anchor.Pin.Pin)),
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
