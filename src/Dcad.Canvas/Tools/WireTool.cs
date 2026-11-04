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
/// A click hits the nearest pin within <paramref name="pinToleranceScreenPx"/> screen pixels (<see cref="PinHitTest"/>).
/// </summary>
public sealed class WireTool(Func<PinRef, PinRef, Wire> wireFactory, Func<WireGraphicId> nextGraphicId, double pinToleranceScreenPx = 8) : ITool
{
    private const double AxisEpsilonMm = 1e-6;

    private readonly List<Point2> _vertices = [];
    private PinGraphicAnchor? _startAnchor;
    private PinRef? _startPin;
    private Point2 _startPosition;

    public bool IsRouting => _startAnchor is not null;

    /// <summary>The device pin the in-progress wire starts on, or null when idle.</summary>
    public PinRef? StartPin => _startPin;

    /// <summary>The last clicked point the segment being drawn runs from, or null when idle.</summary>
    public Point2? SegmentStart => _startAnchor is null ? null : LastPoint;

    /// <summary>
    /// ORTHO (F8): a clicked vertex is pulled onto the same row or column as the previous point.
    /// Independently of this, every segment is routed orthogonally (docs/07-ui-ux.md section 5): a
    /// diagonal step gets a corner, horizontal leg first.
    /// </summary>
    public bool Ortho { get; set; }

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
            _startPosition = start.Position;
            context.State.ToolPreview = [start.Position];
            return;
        }

        if (hit is { } end)
        {
            if (end.Symbol == _startAnchor!.Symbol && end.Pin == _startAnchor.Pin)
            {
                return;
            }

            CloseProfile(end.Position);
            Finish(context, new PinGraphicAnchor(end.Symbol, end.Pin), end.DevicePin);
            return;
        }

        var vertex = Constrain(context.State.Snap?.WorldPoint ?? worldPoint);
        RouteTo(_vertices, LastPoint, vertex);
        _vertices.Add(vertex);
        context.State.ToolPreview = BuildPreview(vertex);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_startAnchor is not null)
        {
            context.State.ToolPreview = BuildPreview(Constrain(context.State.Snap?.WorldPoint ?? worldPoint));
        }
    }

    private Point2 LastPoint => _vertices.Count > 0 ? _vertices[^1] : _startPosition;

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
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

        CloseProfile(position);
        var pending = new PendingOffSheetWire(context.SheetId, _startPin!.Value, _startAnchor, ValueList.From(_vertices), new OffSheetAnchor(position, direction));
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

        CloseProfile(position);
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
                Routing = vertices.Count > 0 ? WireRouting.Manual : WireRouting.Auto,
                Vertices = vertices,
            }),
        ]));

        _startAnchor = null;
        _startPin = null;
        _vertices.Clear();
        context.State.ToolPreview = null;
    }

    /// <summary>The wire as it would be drawn if the next click landed on <paramref name="cursor"/>: start pin, vertices, any corner, cursor.</summary>
    private List<Point2> BuildPreview(Point2 cursor)
    {
        var preview = new List<Point2>(_vertices.Count + 3) { _startPosition };
        preview.AddRange(_vertices);
        RouteTo(preview, LastPoint, cursor);
        if (preview[^1] != cursor)
        {
            preview.Add(cursor);
        }

        return preview;
    }

    /// <summary>Via points make a Manual profile, which needs its last corner; with none the wire is Auto and the router draws it (WR-03).</summary>
    private void CloseProfile(Point2 end)
    {
        if (_vertices.Count > 0)
        {
            RouteTo(_vertices, LastPoint, end);
        }
    }

    /// <summary>Appends the corner needed to reach <paramref name="to"/> from <paramref name="from"/> with horizontal and vertical legs only.</summary>
    private static void RouteTo(List<Point2> points, Point2 from, Point2 to)
    {
        if (Math.Abs(from.X - to.X) > AxisEpsilonMm && Math.Abs(from.Y - to.Y) > AxisEpsilonMm)
        {
            points.Add(new Point2(to.X, from.Y));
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
