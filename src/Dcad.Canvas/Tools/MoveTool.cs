// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// Drags the currently selected symbols; attached wire graphics follow because their endpoints come
/// from the pin anchors (<see cref="MoveSymbols"/> already handles that).
/// </summary>
public sealed class MoveTool : ITool
{
    private Point2? _start;
    private IReadOnlyList<SymbolInstanceId>? _movingSymbols;

    /// <summary>ORTHO (F8): the move is constrained to its dominant axis.</summary>
    public bool Ortho { get; set; }

    /// <summary>How far the selection goes if released at <paramref name="current"/> (the snapped pointer); null when no
    /// move is in progress.</summary>
    public Point2? DeltaTo(Point2 current)
    {
        if (_start is not { } start || _movingSymbols is not { Count: > 0 })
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
        _movingSymbols = context.State.Selected
            .Where(o => o.Kind == RenderOwnerKind.SymbolInstance)
            .Select(o => new SymbolInstanceId(o.Id))
            .ToList();
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_start is not { } start || _movingSymbols is not { Count: > 0 })
        {
            return;
        }

        context.State.ToolPreview = [start, worldPoint];
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.State.ToolPreview = null;
        var moved = DeltaTo(context.State.Snap?.WorldPoint ?? worldPoint);
        var symbols = _movingSymbols;
        _start = null;
        _movingSymbols = null;
        if (moved is not { } delta || symbols is null || (delta.X == 0 && delta.Y == 0))
        {
            return;
        }

        context.Commands.Add(new MoveSymbols(context.SheetId, ValueList.From(symbols), delta));
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = null;
        _movingSymbols = null;
        context.State.ToolPreview = null;
    }
}
