// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Moving a drawn shape as a whole: the one place that knows where each kind of shape keeps its points.</summary>
public static class PrimitiveMove
{
    /// <summary><paramref name="primitive"/> moved by <paramref name="delta"/>, its style kept. A path stays where it is: its
    /// points are in its path data.</summary>
    public static Primitive MovedBy(this Primitive primitive, Point2 delta)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        return primitive switch
        {
            LinePrimitive l => l with { From = l.From + delta, To = l.To + delta },
            PolylinePrimitive pl => pl with { Points = Collections.ValueList.From(pl.Points.Select(p => p + delta)) },
            ArcPrimitive a => a with { Center = a.Center + delta },
            CirclePrimitive c => c with { Center = c.Center + delta },
            RectanglePrimitive r => r with { Corner1 = r.Corner1 + delta, Corner2 = r.Corner2 + delta },
            EllipsePrimitive e => e with { Center = e.Center + delta },
            TextPrimitive t => t with { Position = t.Position + delta },
            _ => primitive,
        };
    }
}
