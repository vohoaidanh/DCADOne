// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Drawing;

/// <summary>The snaps of a drawing (CE-03). The steps are the component editor's defaults (pins and property texts 2.5 mm, graphics
/// 1.25 mm, Alt 0.25 mm); a host with another drawing (a formboard) gives its own step (ADR 0022).</summary>
public static class DrawSnap
{
    public const double PinStep = 2.5;

    public const double GraphicStep = 1.25;

    public const double FineStep = 0.25;

    public static double Step(bool fine) => fine ? FineStep : GraphicStep;

    public static Point2 Snap(Point2 p, double step) =>
        step <= 0 ? p : new Point2(Math.Round(p.X / step) * step, Math.Round(p.Y / step) * step);

    /// <summary>Shift while drawing a line: the end on the nearest 45° ray from the start.</summary>
    public static Point2 Angle45(Point2 from, Point2 to)
    {
        var d = to - from;
        var length = Math.Sqrt((d.X * d.X) + (d.Y * d.Y));
        if (length == 0)
        {
            return to;
        }

        var angle = Math.Round(Math.Atan2(d.Y, d.X) / (Math.PI / 4)) * (Math.PI / 4);
        var x = Math.Round(Math.Cos(angle), 12);
        var y = Math.Round(Math.Sin(angle), 12);
        var along = Math.Abs(x) > 0 && Math.Abs(y) > 0 ? Math.Max(Math.Abs(d.X), Math.Abs(d.Y)) * Math.Sqrt(2) : length;
        return from + new Point2(x * along, y * along);
    }
}
