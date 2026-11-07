// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>RECTANGLE / REC (TX-06): draws a rectangle between two diagonally opposite corner points.</summary>
public sealed class DrawRectangleTool(Func<SheetGraphicId> nextId) : ITool
{
    private Point2? _firstCorner;

    public bool IsDrawing => _firstCorner is not null;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapped = context.State.Snap?.WorldPoint ?? worldPoint;
        if (_firstCorner is null)
        {
            _firstCorner = snapped;
            context.State.ToolPreview = [_firstCorner.Value, _firstCorner.Value];
        }
        else
        {
            var secondCorner = snapped;
            if (secondCorner != _firstCorner.Value)
            {
                context.Commands.Add(new AddSheetGraphic(context.SheetId, new SheetGraphic
                {
                    Id = nextId(),
                    Primitive = new RectanglePrimitive(_firstCorner.Value, secondCorner),
                }));
            }

            Cancel(context);
        }
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_firstCorner is { } c1)
        {
            var c2 = context.State.Snap?.WorldPoint ?? worldPoint;
            context.State.ToolPreview = [c1, new Point2(c2.X, c1.Y), c2, new Point2(c1.X, c2.Y), c1];
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _firstCorner = null;
        context.State.ToolPreview = null;
    }
}

