// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>TEXT: places a free text note at the clicked (snapped) point.</summary>
public sealed class PlaceTextTool(string text, Func<TextNoteId> nextId) : ITool
{
    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        context.Commands.Add(new AddText(context.SheetId, new TextNote { Id = nextId(), Text = text, Position = position }));
        Cancel(context);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        context.State.GhostText = new GhostText(text, position, DrawingStyle.NoteHeightMm);
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.State.GhostText = null;
    }
}
