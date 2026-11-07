// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>LINE / LI (TX-05): draws a straight line between two clicked (snapped) points.</summary>
public sealed class DrawLineTool(Func<SheetGraphicId> nextId) : ITool
{
    private Point2? _start;

    public bool IsDrawing => _start is not null;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapped = context.State.Snap?.WorldPoint ?? worldPoint;
        if (_start is null)
        {
            _start = snapped;
            context.State.ToolPreview = [_start.Value, _start.Value];
        }
        else
        {
            var end = snapped;
            if (end != _start.Value)
            {
                context.Commands.Add(new AddSheetGraphic(context.SheetId, new SheetGraphic
                {
                    Id = nextId(),
                    Primitive = new LinePrimitive(_start.Value, end),
                }));
            }

            Cancel(context);
        }
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_start is { } start)
        {
            var current = context.State.Snap?.WorldPoint ?? worldPoint;
            context.State.ToolPreview = [start, current];
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _start = null;
        context.State.ToolPreview = null;
    }
}

