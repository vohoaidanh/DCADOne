// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>POLYLINE / PL (TX-05): draws a polyline through clicked points. Enter or double-click to finish.</summary>
public sealed class DrawPolylineTool(Func<SheetGraphicId> nextId) : ITool
{
    private readonly List<Point2> _points = [];

    public bool IsDrawing => _points.Count > 0;

    public IReadOnlyList<Point2> Points => _points;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapped = context.State.Snap?.WorldPoint ?? worldPoint;
        if (_points.Count == 0 || _points[^1] != snapped)
        {
            _points.Add(snapped);
        }

        context.State.ToolPreview = [.. _points, snapped];
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_points.Count > 0)
        {
            var current = context.State.Snap?.WorldPoint ?? worldPoint;
            context.State.ToolPreview = [.. _points, current];
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public bool Finish(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_points.Count >= 2)
        {
            context.Commands.Add(new AddSheetGraphic(context.SheetId, new SheetGraphic
            {
                Id = nextId(),
                Primitive = new PolylinePrimitive([.. _points], Closed: false),
            }));
            Cancel(context);
            return true;
        }

        Cancel(context);
        return false;
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _points.Clear();
        context.State.ToolPreview = null;
    }
}

