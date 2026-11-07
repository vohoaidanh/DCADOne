// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>ELLIPSE / EL (TX-06): draws an ellipse with center and horizontal/vertical radii.</summary>
public sealed class DrawEllipseTool(Func<SheetGraphicId> nextId) : ITool
{
    private const int EllipsePreviewSegments = 36;
    private Point2? _center;

    public bool IsDrawing => _center is not null;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapped = context.State.Snap?.WorldPoint ?? worldPoint;
        if (_center is null)
        {
            _center = snapped;
            context.State.ToolPreview = [_center.Value, _center.Value];
        }
        else
        {
            var edge = snapped;
            var rx = Math.Abs(edge.X - _center.Value.X);
            var ry = Math.Abs(edge.Y - _center.Value.Y);
            if (rx > 0.05 && ry > 0.05)
            {
                context.Commands.Add(new AddSheetGraphic(context.SheetId, new SheetGraphic
                {
                    Id = nextId(),
                    Primitive = new EllipsePrimitive(_center.Value, rx, ry),
                }));
            }

            Cancel(context);
        }
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_center is { } c)
        {
            var edge = context.State.Snap?.WorldPoint ?? worldPoint;
            var rx = Math.Abs(edge.X - c.X);
            var ry = Math.Abs(edge.Y - c.Y);
            if (rx > 0.01 && ry > 0.01)
            {
                var preview = new Point2[EllipsePreviewSegments + 1];
                for (var i = 0; i < EllipsePreviewSegments; i++)
                {
                    var angle = i * 2.0 * Math.PI / EllipsePreviewSegments;
                    preview[i] = new Point2(c.X + (rx * Math.Cos(angle)), c.Y + (ry * Math.Sin(angle)));
                }

                preview[EllipsePreviewSegments] = preview[0];
                context.State.ToolPreview = preview;
            }
            else
            {
                context.State.ToolPreview = [c, edge];
            }
        }
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _center = null;
        context.State.ToolPreview = null;
    }
}

