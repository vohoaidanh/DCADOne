// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Frozen;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// MOVE: from a base point to a destination, for the current selection (<see cref="SheetMove.Targets"/>). Attached wire
/// drawings follow because their ends come from the pin anchors.
/// </summary>
public sealed class MoveTool : ITool
{
    private Point2? _start;
    private IReadOnlySet<EntityRef>? _moving;

    /// <summary>ORTHO (F8): the move is constrained to its dominant axis.</summary>
    public bool Ortho { get; set; }

    /// <summary>How far the selection goes if released at <paramref name="current"/> (the snapped pointer); null when no
    /// move is in progress.</summary>
    public Point2? DeltaTo(Point2 current)
    {
        if (_start is not { } start || _moving is not { Count: > 0 })
        {
            return null;
        }

        var delta = new Point2(current.X - start.X, current.Y - start.Y);
        return !Ortho ? delta
            : Math.Abs(delta.X) >= Math.Abs(delta.Y) ? new Point2(delta.X, 0)
            : new Point2(0, delta.Y);
    }

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = worldPoint;
        _moving = context.Document.Sheets.TryGetValue(context.SheetId, out var sheet) ? SheetMove.Targets(sheet, context.State.Selected) : FrozenSet<EntityRef>.Empty;
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_start is not { } start || _moving is not { Count: > 0 } moving
            || !context.Document.Sheets.TryGetValue(context.SheetId, out var sheet)
            || DeltaTo(context.State.Snap?.WorldPoint ?? worldPoint) is not { } delta)
        {
            return;
        }

        context.State.ToolPreview = [start, worldPoint];
        context.State.Moving = SheetMove.Preview(context.Scene, sheet, moving, delta, context.Document.Settings.Drawing.KeepWiresApart);
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.State.ToolPreview = null;
        context.State.Moving = null;
        var moved = DeltaTo(context.State.Snap?.WorldPoint ?? worldPoint);
        var items = _moving;
        _start = null;
        _moving = null;
        if (moved is not { } delta || items is null || (delta.X == 0 && delta.Y == 0))
        {
            return;
        }

        SheetMove.Emit(context, items, delta);
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = null;
        _moving = null;
        context.State.ToolPreview = null;
        context.State.Moving = null;
    }
}
