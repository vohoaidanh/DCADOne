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
    public Rotation Rotation { get; private set; } = Rotation.R0;

    public void Rotate(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Rotation = Rotation.Add(Rotation.R90);
        if (context.State.GhostText is { } ghost)
        {
            context.State.GhostText = ghost with { Rotation = Rotation };
        }
    }

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        context.Commands.Add(new AddText(context.SheetId, new TextNote { Id = nextId(), Text = text, Position = position, Rotation = Rotation }));
        Cancel(context);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        context.State.GhostText = new GhostText(text, position, DrawingStyle.NoteHeightMm, Rotation);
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
