// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>Places one symbol of <paramref name="deviceId"/> per click, snapped if the context has a current snap.</summary>
public sealed class PlaceSymbolTool(DeviceId deviceId, Func<SymbolInstanceId> nextId) : ITool
{
    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        context.Commands.Add(new PlaceSymbol(context.SheetId, new SymbolInstance { Id = nextId(), DeviceId = deviceId, Position = position }));
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        context.State.ToolPreview = [position];
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.State.ToolPreview = null;
    }
}
