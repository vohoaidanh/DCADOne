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
/// WR-06: click a pin, then another pin: the wire is routed automatically, and the preview is that same route. Clicks on
/// paper in between are via points, which make the wire follow them (Manual); Backspace takes the last one back.
/// <see cref="FinishOffSheet"/> ends the drawing off-sheet instead: the other device pin cannot be hit-tested on this
/// sheet, so the host supplies it along with the off-sheet marker's position and direction.
/// Emits one <see cref="Transaction"/> of <see cref="AddWire"/> + <see cref="AddWireGraphic"/> on completion, so drawing a
/// wire is a single undo step and the pair is validated together.
/// A click hits the nearest pin within <paramref name="pinToleranceScreenPx"/> screen pixels (<see cref="PinHitTest"/>).
/// See the table in docs/ui/schematic/items/wires.md.
/// </summary>
public sealed class WireTool(Func<PinRef, PinRef, Wire> wireFactory, Func<WireGraphicId> nextGraphicId, double pinToleranceScreenPx = 8) : ITool
{
    private const double AxisEpsilonMm = 1e-6;

    private readonly List<(Point2 Point, bool HorizontalFirst)> _via = [];
    private PinGraphicAnchor? _startAnchor;
    private PinRef? _startPin;
    private bool _startPressed; // the button that chose the first pin is still down
    private Point2 _startPosition;
    private Direction _startLeaving;
    private Point2 _pointer;
    private bool _horizontalFirst = true;

    public bool IsRouting => _startAnchor is not null;

    /// <summary>The device pin the in-progress wire starts on, or null when idle.</summary>
    public PinRef? StartPin => _startPin;

    /// <summary>The last clicked point the segment being drawn runs from, or null when idle.</summary>
    public Point2? SegmentStart => _startAnchor is null ? null : LastPoint;

    /// <summary>
    /// ORTHO (F8): a clicked via point is pulled onto the same row or column as the previous point.
    /// Independently of this, a step between via points is horizontal and vertical legs (docs/07-ui-ux.md section 5).
    /// </summary>
    public bool Ortho { get; set; }

    /// <summary>The step being drawn turns after its horizontal leg; false, after its vertical one (SC-TOOL-01). A step already clicked keeps its corner.</summary>
    public bool HorizontalFirst
    {
        get => _horizontalFirst;
        set
        {
            if (_horizontalFirst != value)
            {
                _horizontalFirst = value;
                HorizontalFirstChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? HorizontalFirstChanged;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _pointer = worldPoint;
        var hit = HitTestPin(context, worldPoint);

        if (_startAnchor is null)
        {
            if (hit is not { } start)
            {
                return;
            }

            _startAnchor = new PinGraphicAnchor(start.Symbol, start.Pin);
            _startPin = start.DevicePin;
            _startPosition = start.Position;
            _startLeaving = start.Leaving;
            _startPressed = true;
            context.State.ToolPreview = [start.Position];
            return;
        }

        if (hit is { } end)
        {
            if (end.Symbol == _startAnchor!.Symbol && end.Pin == _startAnchor.Pin)
            {
                return;
            }

            Finish(context, new PinGraphicAnchor(end.Symbol, end.Pin), end.DevicePin, end.Position);
            return;
        }

        _via.Add((Constrain(context.State.Snap?.WorldPoint ?? worldPoint), HorizontalFirst));
        ShowPreview(context);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _pointer = worldPoint;
        if (_startAnchor is not null)
        {
            ShowPreview(context);
        }
    }

    private Point2 LastPoint => _via.Count > 0 ? _via[^1].Point : _startPosition;

    /// <summary>CR-55: a wire pulled from pin to pin in one drag ends where the button is let go; let go anywhere else, the wire goes on as
    /// after a click on its first pin.</summary>
    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pulled = _startPressed;
        _startPressed = false;
        if (pulled && _startAnchor is { } from && _via.Count == 0 && HitTestPin(context, worldPoint) is { } end && (end.Symbol != from.Symbol || end.Pin != from.Pin))
        {
            Finish(context, new PinGraphicAnchor(end.Symbol, end.Pin), end.DevicePin, end.Position);
        }
    }

    /// <summary>Backspace: takes back the last via point; false when there is none.</summary>
    public bool RemoveLastVia(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_via.Count == 0)
        {
            return false;
        }

        _via.RemoveAt(_via.Count - 1);
        ShowPreview(context);
        return true;
    }

    /// <summary>Space: the other way round the next step between via points (SC-TOOL-01).</summary>
    public void FlipFirstBend(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        HorizontalFirst = !HorizontalFirst;
        if (_startAnchor is not null)
        {
            ShowPreview(context);
        }
    }

    /// <summary>
    /// Breaks the in-progress wire off-sheet at <paramref name="position"/> without an other end yet (docs/07-ui-ux.md
    /// section 6, step 1): nothing is committed - the returned pending wire is finished on another sheet by
    /// <see cref="ContinueOffSheetWireTool"/> - and this tool is ready for a new wire. Null when no wire is being drawn.
    /// </summary>
    public PendingOffSheetWire? BreakOffSheet(ToolContext context, Point2 position, Direction direction)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_startAnchor is null)
        {
            return null;
        }

        var pending = new PendingOffSheetWire(context.SheetId, _startPin!.Value, _startAnchor, ProfileTo(position), new OffSheetAnchor(position, direction));
        Cancel(context);
        return pending;
    }

    /// <summary>Ends the in-progress wire off-sheet, connecting to <paramref name="otherEnd"/> (a pin on another sheet).</summary>
    public void FinishOffSheet(ToolContext context, PinRef otherEnd, Point2 position, Direction direction)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_startAnchor is null)
        {
            return;
        }

        Finish(context, new OffSheetAnchor(position, direction), otherEnd, position);
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _startAnchor = null;
        _startPin = null;
        _startPressed = false;
        _via.Clear();
        context.State.ToolPreview = null;
    }

    private void Finish(ToolContext context, GraphicAnchor endAnchor, PinRef endPin, Point2 endPosition)
    {
        var startAnchor = _startAnchor!;
        var vertices = ProfileTo(endPosition);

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
                Routing = vertices.Count > 0 ? WireRouting.Manual : WireRouting.Auto,
                Vertices = vertices,
            }),
        ]));

        Cancel(context);
    }

    private void ShowPreview(ToolContext context) => context.State.ToolPreview = BuildPreview(context, _pointer);

    /// <summary>The wire as it would be drawn if the next click landed on <paramref name="pointer"/>: the route the wire will
    /// take over a pin, one to the pointer as if it were a pin facing back, or the steps through the via points.</summary>
    private List<Point2> BuildPreview(ToolContext context, Point2 pointer)
    {
        var pin = HitTestPin(context, pointer);
        var cursor = pin?.Position ?? Constrain(context.State.Snap?.WorldPoint ?? pointer);
        if (_via.Count == 0)
        {
            var leavingCursor = pin?.Leaving ?? WireRouter.Toward(cursor, _startPosition);
            var routed = WirePreview.Routed(_startPosition, _startLeaving, cursor, leavingCursor);
            return [.. pin is null ? routed.Points : WirePreview.New(context, routed)];
        }

        return [_startPosition, .. ProfileTo(cursor), cursor];
    }

    /// <summary>The vertices of a path through the via points that ends at <paramref name="end"/>; empty with no via point, which leaves it to the router.</summary>
    private ValueList<Point2> ProfileTo(Point2 end)
    {
        if (_via.Count == 0)
        {
            return [];
        }

        var points = new List<Point2>(_via.Count * 2);
        var from = _startPosition;
        foreach (var (via, horizontalFirst) in _via)
        {
            AddCorner(points, from, via, horizontalFirst);
            points.Add(via);
            from = via;
        }

        AddCorner(points, from, end, HorizontalFirst);
        return ValueList.From(points);
    }

    /// <summary>Appends the corner needed to reach <paramref name="to"/> from <paramref name="from"/> with horizontal and vertical legs only.</summary>
    private static void AddCorner(List<Point2> points, Point2 from, Point2 to, bool horizontalFirst)
    {
        if (Math.Abs(from.X - to.X) > AxisEpsilonMm && Math.Abs(from.Y - to.Y) > AxisEpsilonMm)
        {
            points.Add(horizontalFirst ? new Point2(to.X, from.Y) : new Point2(from.X, to.Y));
        }
    }

    private Point2 Constrain(Point2 point)
    {
        if (!Ortho || _startAnchor is null)
        {
            return point;
        }

        var from = LastPoint;
        return Math.Abs(point.X - from.X) >= Math.Abs(point.Y - from.Y) ? new Point2(point.X, from.Y) : new Point2(from.X, point.Y);
    }

    private PinHit? HitTestPin(ToolContext context, Point2 point) => PinHitTest.Nearest(context, point, pinToleranceScreenPx);
}
