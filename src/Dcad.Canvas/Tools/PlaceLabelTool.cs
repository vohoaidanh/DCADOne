// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// LABEL: click a drawn wire to attach a signal label named <paramref name="signalName"/> at the clicked
/// point on it. A click away from any wire does nothing - an unattached label would name no net.
/// </summary>
public sealed class PlaceLabelTool(string signalName, Func<SignalLabelId> nextId) : ITool
{
    public Rotation Rotation { get; private set; } = Rotation.R0;

    /// <summary>CR-32: the one step the label placed becomes (the wire named with it); null = the label is added alone.</summary>
    public Func<SheetId, SignalLabel, Core.Commands.IDocumentCommand>? Naming { get; init; }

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
        if (WireHitTest.Nearest(context.Scene, worldPoint, context.State.Viewport) is not { } hit)
        {
            return;
        }

        var label = new SignalLabel
        {
            Id = nextId(),
            SignalName = signalName,
            Position = hit.PointOnWire,
            AttachedWireId = hit.Wire,
            Rotation = Rotation,
        };
        context.Commands.Add(Naming?.Invoke(context.SheetId, label) ?? new AddLabel(context.SheetId, label));
        Cancel(context);
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var hit = WireHitTest.Nearest(context.Scene, worldPoint, context.State.Viewport);
        var position = hit?.PointOnWire ?? worldPoint;
        context.State.GhostText = new GhostText(signalName, position, DrawingStyle.NoteHeightMm, Rotation);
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
