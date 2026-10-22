// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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
    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (WireHitTest.Nearest(context.Scene, worldPoint, context.State.Viewport) is not { } hit)
        {
            return;
        }

        context.Commands.Add(new AddLabel(context.SheetId, new SignalLabel
        {
            Id = nextId(),
            SignalName = signalName,
            Position = hit.PointOnWire,
            AttachedWireId = hit.Wire,
        }));
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
    }
}
