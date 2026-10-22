// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// Finishes a <see cref="PendingOffSheetWire"/> on another sheet (docs/07-ui-ux.md section 6, step 2). Optionally
/// click where this sheet's off-sheet arrow goes, then click the wire's other pin; without an arrow click the
/// arrow is put <see cref="DefaultArrowOffsetMm"/> left of the pin. Emits one <see cref="Transaction"/>: the wire,
/// its drawing on the start sheet (start pin → vertices → off-sheet arrow) and its drawing here (arrow → pin),
/// so the cross-sheet wire is one undo step. <see cref="IsComplete"/> turns true once it is emitted.
/// </summary>
public sealed class ContinueOffSheetWireTool(
    PendingOffSheetWire pending,
    Func<PinRef, PinRef, Wire> wireFactory,
    Func<WireGraphicId> nextGraphicId,
    double pinToleranceScreenPx = 8) : ITool
{
    public const double DefaultArrowOffsetMm = 20;

    private Point2? _arrow;

    public PendingOffSheetWire Pending => pending;

    public bool IsComplete { get; private set; }

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (IsComplete || context.SheetId == pending.Sheet)
        {
            return;
        }

        if (PinHitTest.Nearest(context, worldPoint, pinToleranceScreenPx) is not { } pin)
        {
            _arrow = context.State.Snap?.WorldPoint ?? worldPoint;
            context.State.ToolPreview = [_arrow.Value];
            return;
        }

        if (pin.DevicePin == pending.StartPin)
        {
            return;
        }

        var arrow = _arrow ?? new Point2(pin.Position.X - DefaultArrowOffsetMm, pin.Position.Y);
        var direction = arrow.X <= pin.Position.X ? Direction.Left : Direction.Right;
        var corner = arrow.Y == pin.Position.Y ? null : (Point2?)new Point2(pin.Position.X, arrow.Y);
        var wire = wireFactory(pending.StartPin, pin.DevicePin);
        context.Commands.Add(new Transaction($"Add wire {wire.Number}",
        [
            new AddWire(wire),
            new AddWireGraphic(pending.Sheet, new WireGraphic
            {
                Id = nextGraphicId(),
                WireId = wire.Id,
                Start = pending.StartAnchor,
                End = pending.Break,
                Vertices = pending.Vertices,
            }),
            new AddWireGraphic(context.SheetId, new WireGraphic
            {
                Id = nextGraphicId(),
                WireId = wire.Id,
                Start = new OffSheetAnchor(arrow, direction),
                End = new PinGraphicAnchor(pin.Symbol, pin.Pin),
                Vertices = corner is { } c ? [c] : [],
            }),
        ]));
        IsComplete = true;
        context.State.ToolPreview = null;
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_arrow is { } arrow && !IsComplete)
        {
            context.State.ToolPreview = [arrow, context.State.Snap?.WorldPoint ?? worldPoint];
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _arrow = null;
        context.State.ToolPreview = null;
    }
}
