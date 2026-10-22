// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Devices;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.App.Schematic;

/// <summary>
/// SPLICE (SP, docs/07-ui-ux.md section 4): click a drawn wire A-B to insert a splice device there and split
/// the wire into A-SP.1 and SP.2-B, its drawing split at the click, as one <see cref="Transaction"/>. Both
/// halves keep the original wire's properties (CSA, color, signal...); the first keeps its number, the second
/// gets the next free one; labels attached to it move to the first half. Only a wire drawn exactly once, on
/// this sheet, and not a cable core, is spliced for now - anything else is reported, not guessed.
/// </summary>
public sealed class InsertSpliceTool(Action<string> report) : ITool
{
    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (WireHitTest.Nearest(context.Scene, worldPoint, context.State.Viewport) is not { } hit)
        {
            return;
        }

        var (command, error) = Create(context, hit);
        if (command is null)
        {
            report($"SPLICE: {error}");
            return;
        }

        context.Commands.Add(command);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
    }

    private static (IDocumentCommand? Command, string? Error) Create(ToolContext context, WireHit hit)
    {
        var document = context.Document;
        if (!document.Wires.TryGetValue(hit.Wire, out var wire))
        {
            return (null, "the wire no longer exists.");
        }

        if (wire.CableId is not null)
        {
            return (null, "the wire is a cable core; splicing cable cores is not supported.");
        }

        var drawings = document.Sheets.Values.SelectMany(s => s.WireGraphics.Values.Where(g => g.WireId == wire.Id).Select(g => (Sheet: s, Graphic: g))).ToList();
        if (drawings.Count != 1 || drawings[0].Sheet.Id != context.SheetId)
        {
            return (null, "only a wire drawn once, on this sheet, can be spliced for now.");
        }

        var (sheet, graphic) = drawings[0];
        var drawn = context.Scene.Items.OfType<WireRenderItem>().FirstOrDefault(i => i.Owner == RenderOwner.Of(wire.Id))?.Points;
        if (drawn is not { Count: >= 2 })
        {
            return (null, "the wire's drawing could not be located.");
        }

        var segment = NearestSegment(drawn, hit.PointOnWire);
        var spliceId = DeviceId.New();
        var symbolId = SymbolInstanceId.New();
        var pin1 = new PinGraphicAnchor(symbolId, new LocalPinRef("P", "1"));
        var pin2 = new PinGraphicAnchor(symbolId, new LocalPinRef("P", "2"));
        var first = wire with { Id = WireId.New(), B = new PinRef(spliceId, "P", "1") };
        var second = wire with { Id = WireId.New(), A = new PinRef(spliceId, "P", "2"), Number = WireDefaults.NextNumber(document) };

        // The drawing runs Start -> End; its Start is either the wire's A end (normal) or its B end.
        var startIsA = !(graphic.Start is PinGraphicAnchor start
                         && sheet.Symbols.TryGetValue(start.Symbol, out var startSymbol)
                         && new PinRef(startSymbol.DeviceId, start.Pin.Port, start.Pin.Pin) == wire.B);
        var before = new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = startIsA ? first.Id : second.Id,
            Start = graphic.Start,
            End = startIsA ? pin1 : pin2,
            Vertices = ValueList.From(graphic.Vertices.Take(segment)),
        };
        var after = new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = startIsA ? second.Id : first.Id,
            Start = startIsA ? pin2 : pin1,
            End = graphic.End,
            Vertices = ValueList.From(graphic.Vertices.Skip(segment)),
        };

        var tag = DeviceTagSuggester.Suggest(PartCategory.Splice, document.Devices.Values.Select(d => d.Tag));
        var commands = new List<IDocumentCommand>
        {
            new AddDevice(new Device { Id = spliceId, Tag = tag, PartId = BuiltInParts.Splice, DynamicPinCount = 2 }),
            new PlaceSymbol(context.SheetId, new SymbolInstance { Id = symbolId, DeviceId = spliceId, Position = hit.PointOnWire }),
            new DeleteWire(wire.Id),
            new AddWire(first),
            new AddWire(second),
            new AddWireGraphic(context.SheetId, before),
            new AddWireGraphic(context.SheetId, after),
        };
        foreach (var label in sheet.Labels.Values.Where(l => l.AttachedWireId == wire.Id))
        {
            commands.Add(new RemoveLabel(context.SheetId, label.Id));
            commands.Add(new AddLabel(context.SheetId, label with { AttachedWireId = first.Id }));
        }

        return (new Transaction($"Insert splice {tag}", commands), null);
    }

    /// <summary>The index of the drawn segment (between point i and i + 1) nearest <paramref name="point"/>.</summary>
    private static int NearestSegment(ValueList<Point2> points, Point2 point)
    {
        var best = 0;
        var bestDistance = double.PositiveInfinity;
        for (var i = 0; i < points.Count - 1; i++)
        {
            var on = ClosestPoint(point, points[i], points[i + 1]);
            var distance = (on.X - point.X) * (on.X - point.X) + (on.Y - point.Y) * (on.Y - point.Y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    private static Point2 ClosestPoint(Point2 p, Point2 a, Point2 b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var lengthSq = dx * dx + dy * dy;
        var t = lengthSq == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSq, 0, 1);
        return new Point2(a.X + t * dx, a.Y + t * dy);
    }
}
