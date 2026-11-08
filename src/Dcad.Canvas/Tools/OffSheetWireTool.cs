// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// A seamless 4-click tool for drawing cross-sheet or on-sheet broken wires with off-sheet arrows:
/// 1. Click start device pin (Pin A).
/// 2. Click arbitrary location to place departure arrow (Space to rotate).
/// 3. Click arbitrary location on this or another sheet to place arrival arrow (Space to rotate).
/// 4. Click destination device pin (Pin B) to complete the physical wire.
/// </summary>
public sealed class OffSheetWireTool(
    Func<PinRef, PinRef, Wire> wireFactory,
    Func<WireGraphicId> nextGraphicId,
    double pinToleranceScreenPx = 8,
    Action<string>? statusReporter = null) : ITool
{
    public enum OffSheetStage
    {
        PickStartPin,
        PlaceSourceArrow,
        PlaceDestArrow,
        PickEndPin,
    }

    private SheetId _startSheetId;
    private PinRef _startPin;
    private PinGraphicAnchor? _startAnchor;
    private Point2 _startPosition;
    private Direction _startLeaving;

    private Point2 _sourceArrowPosition;
    private Direction _sourceArrowDirection = Direction.Right;
    private readonly List<(Point2 Point, bool HorizontalFirst)> _sourceVia = [];
    private ValueList<Point2> _sourceVertices = [];

    private SheetId _destSheetId;
    private Point2 _destArrowPosition;
    private Direction _destArrowDirection = Direction.Left;
    private readonly List<(Point2 Point, bool HorizontalFirst)> _destVia = [];

    public OffSheetStage CurrentStage { get; private set; } = OffSheetStage.PickStartPin;

    public IReadOnlyList<IReadOnlyList<Point2>> SourcePreviews { get; private set; } = [];

    public bool IsComplete { get; private set; }

    public bool IsInProgress => CurrentStage != OffSheetStage.PickStartPin;

    public void Rotate(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (CurrentStage == OffSheetStage.PlaceSourceArrow)
        {
            _sourceArrowDirection = RotateNext(_sourceArrowDirection);
            UpdatePreview(context, context.State.Snap?.WorldPoint ?? _sourceArrowPosition);
        }
        else if (CurrentStage == OffSheetStage.PlaceDestArrow)
        {
            _destArrowDirection = RotateNext(_destArrowDirection);
            UpdatePreview(context, context.State.Snap?.WorldPoint ?? _destArrowPosition);
        }
    }

    public void Mirror(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (CurrentStage == OffSheetStage.PlaceSourceArrow)
        {
            _sourceArrowDirection = MirrorDirection(_sourceArrowDirection);
            UpdatePreview(context, context.State.Snap?.WorldPoint ?? _sourceArrowPosition);
        }
        else if (CurrentStage == OffSheetStage.PlaceDestArrow)
        {
            _destArrowDirection = MirrorDirection(_destArrowDirection);
            UpdatePreview(context, context.State.Snap?.WorldPoint ?? _destArrowPosition);
        }
    }

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var targetPoint = context.State.Snap?.WorldPoint ?? worldPoint;

        switch (CurrentStage)
        {
            case OffSheetStage.PickStartPin:
                if (PinHitTest.Nearest(context, worldPoint, pinToleranceScreenPx) is { } startPinHit)
                {
                    _startSheetId = context.SheetId;
                    _startPin = startPinHit.DevicePin;
                    _startAnchor = new PinGraphicAnchor(startPinHit.Symbol, startPinHit.Pin);
                    _startPosition = startPinHit.Position;
                    _startLeaving = startPinHit.Leaving;
                    _sourceArrowDirection = startPinHit.Leaving != default ? startPinHit.Leaving : Direction.Right;
                    CurrentStage = OffSheetStage.PlaceSourceArrow;
                    statusReporter?.Invoke("Click to place the departure arrow (Space to rotate direction).");
                    UpdatePreview(context, targetPoint);
                }

                break;

            case OffSheetStage.PlaceSourceArrow:
                _sourceArrowPosition = targetPoint;
                _sourceVertices = ProfileTo(_startPosition, _sourceVia, targetPoint);
                IReadOnlyList<Point2> sourceRoute;
                if (_sourceVertices.Count > 0)
                {
                    var r = new List<Point2> { _startPosition };
                    r.AddRange(_sourceVertices);
                    r.Add(_sourceArrowPosition);
                    sourceRoute = r;
                }
                else
                {
                    sourceRoute = WireRouter.Route(_startPosition, _startLeaving, _sourceArrowPosition, WireRouter.Opposite(_sourceArrowDirection));
                }
                var sourceArrow = ArrowPolyline(_sourceArrowPosition, _sourceArrowDirection);
                SourcePreviews = [sourceRoute, sourceArrow];
                CurrentStage = OffSheetStage.PlaceDestArrow;
                _destArrowDirection = WireRouter.Opposite(_sourceArrowDirection);
                statusReporter?.Invoke("Click to place the arrival arrow (on this page or switch tab, Space to rotate).");
                UpdatePreview(context, targetPoint);
                break;

            case OffSheetStage.PlaceDestArrow:
                _destSheetId = context.SheetId;
                _destArrowPosition = targetPoint;
                CurrentStage = OffSheetStage.PickEndPin;
                statusReporter?.Invoke("Click target device pin to connect wire.");
                UpdatePreview(context, targetPoint);
                break;

            case OffSheetStage.PickEndPin:
                if (PinHitTest.Nearest(context, worldPoint, pinToleranceScreenPx) is { } endPinHit)
                {
                    if (context.SheetId == _startSheetId && endPinHit.DevicePin == _startPin)
                    {
                        return;
                    }

                    var endPin = endPinHit.DevicePin;
                    var endAnchor = new PinGraphicAnchor(endPinHit.Symbol, endPinHit.Pin);
                    var destVertices = ProfileTo(_destArrowPosition, _destVia, endPinHit.Position);

                    var wire = wireFactory(_startPin, endPin);
                    var graphic1 = new WireGraphic
                    {
                        Id = nextGraphicId(),
                        WireId = wire.Id,
                        Start = _startAnchor!,
                        End = new OffSheetAnchor(_sourceArrowPosition, _sourceArrowDirection),
                        Routing = _sourceVertices.Count > 0 ? WireRouting.Manual : WireRouting.Auto,
                        Vertices = _sourceVertices,
                    };
                    var graphic2 = new WireGraphic
                    {
                        Id = nextGraphicId(),
                        WireId = wire.Id,
                        Start = new OffSheetAnchor(_destArrowPosition, _destArrowDirection),
                        End = endAnchor,
                        Routing = destVertices.Count > 0 ? WireRouting.Manual : WireRouting.Auto,
                        Vertices = destVertices,
                    };

                    context.Commands.Add(new Transaction($"Add wire {wire.Number}",
                    [
                        new AddWire(wire),
                        new AddWireGraphic(_startSheetId, graphic1),
                        new AddWireGraphic(_destSheetId, graphic2),
                    ]));

                    IsComplete = true;
                    context.State.ToolPreviews = null;
                    context.State.ToolPreview = null;
                    statusReporter?.Invoke($"Cross-sheet wire {wire.Number} added.");
                    Reset();
                }
                else
                {
                    // Add via point to route wire around obstacles
                    _destVia.Add((targetPoint, true));
                    UpdatePreview(context, targetPoint);
                }

                break;
        }
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var targetPoint = context.State.Snap?.WorldPoint ?? worldPoint;
        UpdatePreview(context, targetPoint);
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Reset();
        context.State.ToolPreviews = null;
        context.State.ToolPreview = null;
    }

    private void Reset()
    {
        CurrentStage = OffSheetStage.PickStartPin;
        _startAnchor = null;
        _sourceVia.Clear();
        _destVia.Clear();
        SourcePreviews = [];
    }

    private void UpdatePreview(ToolContext context, Point2 p)
    {
        switch (CurrentStage)
        {
            case OffSheetStage.PickStartPin:
                context.State.ToolPreviews = null;
                context.State.ToolPreview = null;
                break;

            case OffSheetStage.PlaceSourceArrow:
                var route = WireRouter.Route(_startPosition, _startLeaving, p, WireRouter.Opposite(_sourceArrowDirection));
                var arrow1 = ArrowPolyline(p, _sourceArrowDirection);
                context.State.ToolPreviews = [route, arrow1];
                context.State.ToolPreview = null;
                break;

            case OffSheetStage.PlaceDestArrow:
                var arrow2 = ArrowPolyline(p, _destArrowDirection);
                if (context.SheetId == _startSheetId)
                {
                    context.State.ToolPreviews = [.. SourcePreviews, arrow2];
                }
                else
                {
                    context.State.ToolPreviews = [arrow2];
                }

                context.State.ToolPreview = null;
                break;

            case OffSheetStage.PickEndPin:
                var destRoute = WireRouter.Route(_destArrowPosition, WireRouter.Opposite(_destArrowDirection), p, WireRouter.Toward(p, _destArrowPosition));
                var arrow2Placed = ArrowPolyline(_destArrowPosition, _destArrowDirection);
                if (context.SheetId == _startSheetId)
                {
                    context.State.ToolPreviews = [.. SourcePreviews, arrow2Placed, destRoute];
                }
                else
                {
                    context.State.ToolPreviews = [arrow2Placed, destRoute];
                }

                context.State.ToolPreview = null;
                break;
        }
    }

    private static Direction RotateNext(Direction dir) => dir switch
    {
        Direction.Right => Direction.Down,
        Direction.Down => Direction.Left,
        Direction.Left => Direction.Up,
        _ => Direction.Right,
    };

    private static Direction MirrorDirection(Direction dir) => dir switch
    {
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => dir,
    };

    private static List<Point2> ArrowPolyline(Point2 p, Direction dir, double lengthMm = 5.0, double widthMm = 3.0)
    {
        var (ux, uy, vx, vy) = dir switch
        {
            Direction.Left => (-1.0, 0.0, 0.0, 1.0),
            Direction.Right => (1.0, 0.0, 0.0, 1.0),
            Direction.Up => (0.0, 1.0, -1.0, 0.0),
            Direction.Down => (0.0, -1.0, 1.0, 0.0),
            _ => (1.0, 0.0, 0.0, 1.0),
        };

        var halfWidth = widthMm / 2;
        var baseLength = lengthMm * 0.7;

        return
        [
            new(p.X - vx * halfWidth, p.Y - vy * halfWidth),
            new(p.X + ux * baseLength - vx * halfWidth, p.Y + uy * baseLength - vy * halfWidth),
            new(p.X + ux * lengthMm, p.Y + uy * lengthMm),
            new(p.X + ux * baseLength + vx * halfWidth, p.Y + uy * baseLength + vy * halfWidth),
            new(p.X + vx * halfWidth, p.Y + vy * halfWidth),
            new(p.X - vx * halfWidth, p.Y - vy * halfWidth),
        ];
    }

    private static ValueList<Point2> ProfileTo(Point2 start, List<(Point2 Point, bool HorizontalFirst)> vias, Point2 end)
    {
        if (vias.Count == 0)
        {
            return [];
        }

        var points = new List<Point2>(vias.Count * 2);
        var from = start;
        foreach (var (via, horizontalFirst) in vias)
        {
            AddCorner(points, from, via, horizontalFirst);
            points.Add(via);
            from = via;
        }

        AddCorner(points, from, end, horizontalFirst: true);
        return ValueList.From(points);
    }

    private static void AddCorner(List<Point2> points, Point2 from, Point2 to, bool horizontalFirst)
    {
        if (Math.Abs(from.X - to.X) < 1e-6 || Math.Abs(from.Y - to.Y) < 1e-6)
        {
            return;
        }

        points.Add(horizontalFirst ? new Point2(to.X, from.Y) : new Point2(from.X, to.Y));
    }
}
