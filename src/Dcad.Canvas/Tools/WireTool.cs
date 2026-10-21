// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// Click a pin to start, click intermediate points to add vertices, click another pin to finish
/// (pin→vertices→pin). <see cref="FinishOffSheet"/> ends the drawing off-sheet instead: the other
/// device pin cannot be hit-tested on this sheet, so the host supplies it (e.g. picked from a list of
/// the net's other pins) along with the off-sheet marker's position and direction.
/// Emits one <see cref="Transaction"/> of <see cref="AddWire"/> + <see cref="AddWireGraphic"/> on
/// completion, so drawing a wire is a single undo step and the pair is validated together.
/// A click hits the nearest pin within <paramref name="pinToleranceScreenPx"/> screen pixels - the
/// same rule as <see cref="Interaction.SnapEngine"/>'s pin snap, so a pin showing the snap marker is
/// also the pin a click picks, at any zoom.
/// </summary>
public sealed class WireTool(Func<PinRef, PinRef, Wire> wireFactory, Func<WireGraphicId> nextGraphicId, double pinToleranceScreenPx = 8) : ITool
{
    private readonly List<Point2> _vertices = [];
    private PinGraphicAnchor? _startAnchor;
    private PinRef? _startPin;

    public bool IsRouting => _startAnchor is not null;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var hit = HitTestPin(context, worldPoint);

        if (_startAnchor is null)
        {
            if (hit is not { } start)
            {
                return;
            }

            _startAnchor = new PinGraphicAnchor(start.Symbol, start.Pin);
            _startPin = start.DevicePin;
            context.State.ToolPreview = [start.Position];
            return;
        }

        if (hit is { } end)
        {
            if (end.Symbol == _startAnchor!.Symbol && end.Pin == _startAnchor.Pin)
            {
                return;
            }

            Finish(context, new PinGraphicAnchor(end.Symbol, end.Pin), end.DevicePin);
            return;
        }

        var vertex = context.State.Snap?.WorldPoint ?? worldPoint;
        _vertices.Add(vertex);
        context.State.ToolPreview = [.. _vertices];
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_startAnchor is not null)
        {
            context.State.ToolPreview = BuildPreview(context.State.Snap?.WorldPoint ?? worldPoint);
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    /// <summary>Ends the in-progress wire off-sheet, connecting to <paramref name="otherEnd"/> (a pin on another sheet).</summary>
    public void FinishOffSheet(ToolContext context, PinRef otherEnd, Point2 position, Direction direction)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_startAnchor is null)
        {
            return;
        }

        Finish(context, new OffSheetAnchor(position, direction), otherEnd);
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _startAnchor = null;
        _startPin = null;
        _vertices.Clear();
        context.State.ToolPreview = null;
    }

    private void Finish(ToolContext context, GraphicAnchor endAnchor, PinRef endPin)
    {
        var startAnchor = _startAnchor!;
        var vertices = ValueList.From(_vertices);

        var wire = wireFactory(_startPin!.Value, endPin);
        context.Commands.Add(new Transaction($"Add wire {wire.Number}",
        [
            new AddWire(wire),
            new AddWireGraphic(context.SheetId, new WireGraphic
            {
                Id = nextGraphicId(),
                WireId = wire.Id,
                Start = startAnchor,
                End = endAnchor,
                Vertices = vertices,
            }),
        ]));

        _startAnchor = null;
        _startPin = null;
        _vertices.Clear();
        context.State.ToolPreview = null;
    }

    private List<Point2> BuildPreview(Point2 cursor)
    {
        var preview = new List<Point2>(_vertices.Count + 1);
        preview.AddRange(_vertices);
        preview.Add(cursor);
        return preview;
    }

    private PinHit? HitTestPin(ToolContext context, Point2 point)
    {
        var radiusMm = pinToleranceScreenPx / context.State.Viewport.Zoom;
        var probe = new Rect2(point.X - radiusMm, point.Y - radiusMm, point.X + radiusMm, point.Y + radiusMm);
        if (!context.Document.Sheets.TryGetValue(context.SheetId, out var sheet))
        {
            return null;
        }

        PinHit? nearest = null;
        var nearestDistanceSq = radiusMm * radiusMm;
        foreach (var item in context.Scene.Index.Query(probe))
        {
            if (item is not PinMarkerRenderItem pin)
            {
                continue;
            }

            var dx = pin.Position.X - point.X;
            var dy = pin.Position.Y - point.Y;
            var distanceSq = dx * dx + dy * dy;
            if (distanceSq > nearestDistanceSq)
            {
                continue;
            }

            var symbolId = new SymbolInstanceId(pin.Owner.Id);
            if (!sheet.Symbols.TryGetValue(symbolId, out var symbol))
            {
                continue;
            }

            nearest = new PinHit(symbolId, pin.Pin, pin.Position, new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin));
            nearestDistanceSq = distanceSq;
        }

        return nearest;
    }

    private readonly record struct PinHit(SymbolInstanceId Symbol, LocalPinRef Pin, Point2 Position, PinRef DevicePin);
}
