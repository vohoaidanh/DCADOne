// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;

namespace Dcad.Canvas.Tools;

/// <summary>A symbol pin found under the pointer: the drawn pin and the device pin it stands for.</summary>
public readonly record struct PinHit(SymbolInstanceId Symbol, LocalPinRef Pin, Point2 Position, PinRef DevicePin, Direction Leaving = default, bool Connected = false);

/// <summary>
/// The pin a click picks: the nearest pin marker within a tolerance in screen pixels - the same rule as
/// <see cref="Interaction.SnapEngine"/>'s pin snap, so a pin showing the snap marker is the pin a click picks, at any zoom.
/// </summary>
public static class PinHitTest
{
    public static PinHit? Nearest(ToolContext context, Point2 point, double toleranceScreenPx = 8)
    {
        ArgumentNullException.ThrowIfNull(context);
        var radiusMm = toleranceScreenPx / context.State.Viewport.Zoom;
        var probe = new Rect2(point.X - radiusMm, point.Y - radiusMm, point.X + radiusMm, point.Y + radiusMm);
        if (!context.Document.Sheets.TryGetValue(context.SheetId, out var sheet))
        {
            return null;
        }

        PinHit? nearest = null;
        var nearestDistanceSq = radiusMm * radiusMm;
        foreach (var item in context.Scene.Index.Query(probe))
        {
            if (item is not PinMarkerRenderItem pin)
            {
                continue;
            }

            var dx = pin.Position.X - point.X;
            var dy = pin.Position.Y - point.Y;
            var distanceSq = dx * dx + dy * dy;
            if (distanceSq > nearestDistanceSq)
            {
                continue;
            }

            var symbolId = new SymbolInstanceId(pin.Owner.Id);
            if (!sheet.Symbols.TryGetValue(symbolId, out var symbol))
            {
                continue;
            }

            nearest = new PinHit(symbolId, pin.Pin, pin.Position, new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin), pin.Direction, pin.Connected);
            nearestDistanceSq = distanceSq;
        }

        return nearest;
    }
}
