// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// The symbol of a part nothing else draws (SY-07): a box titled with the part's number and a stub per pin, inputs on the
/// left, outputs on the right, power on top and ground below, each pin name inside. Follows the drawing standard (SY-01):
/// the insertion point is the first pin and every connection point lies on the 2.5 mm grid. Deterministic for a given
/// part and (ordered) pin list.
/// </summary>
public sealed class DefaultSymbolGenerator : ISymbolGenerator
{
    private const double PitchMm = 5;
    private const double StubMm = 2.5;
    private const double MinWidthMm = 20;
    private const double MaxWidthMm = 60;
    private const double TitleHeightMm = 2.5;
    private const double NameHeightMm = 2;
    private const double TextMarginMm = 1;

    /// <summary>An estimate of a character's width against its height: text has no alignment yet (CORE-B4).</summary>
    private const double CharWidthRatio = 0.6;

    public SymbolDef Generate(Part part, IReadOnlyList<LocalPinRef> pins)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(pins);

        // A subset can name a pin twice (nothing rejects it, and a part change can merge two pins): it is drawn once.
        var unique = pins.Distinct().ToList();
        var named = unique.Select(p => (Pin: p, Def: PartPins.FindPinDef(part, p))).ToList();
        var left = new List<LocalPinRef>();
        var right = new List<LocalPinRef>();
        var top = new List<LocalPinRef>();
        var bottom = new List<LocalPinRef>();
        foreach (var (pin, def) in named)
        {
            Side(def, left, right, top, bottom).Add(pin);
        }

        var nameOf = named.ToDictionary(n => n.Pin, n => n.Def?.Name ?? string.Empty);
        var width = Width(left.Concat(right).Max(p => (int?)nameOf[p].Length) ?? 0, Math.Max(top.Count, bottom.Count));
        var rows = Math.Max(1, Math.Max(left.Count, right.Count));
        var height = (rows + 2) * PitchMm;
        double RowY(int row) => height - ((row + 2) * PitchMm);

        var graphics = new List<Primitive> { new RectanglePrimitive(new Point2(0, 0), new Point2(width, height)) };
        var anchors = new Dictionary<LocalPinRef, SymbolPinAnchor>();
        void AddPin(LocalPinRef pin, Point2 body, Point2 end, Direction outward)
        {
            graphics.Add(new LinePrimitive(body, end));
            anchors[pin] = new SymbolPinAnchor(pin, end, outward);
        }

        var nameWidth = (width / 2) - TextMarginMm;
        for (var i = 0; i < left.Count; i++)
        {
            AddPin(left[i], new Point2(0, RowY(i)), new Point2(-StubMm, RowY(i)), Direction.Left);
            AddText(graphics, Fit(nameOf[left[i]], nameWidth, NameHeightMm), TextMarginMm, RowY(i) - (NameHeightMm / 2), NameHeightMm);
        }

        for (var i = 0; i < right.Count; i++)
        {
            AddPin(right[i], new Point2(width, RowY(i)), new Point2(width + StubMm, RowY(i)), Direction.Right);
            var name = Fit(nameOf[right[i]], nameWidth, NameHeightMm);
            AddText(graphics, name, width - TextMarginMm - (name.Length * NameHeightMm * CharWidthRatio), RowY(i) - (NameHeightMm / 2), NameHeightMm);
        }

        for (var i = 0; i < top.Count; i++)
        {
            var x = (i + 1) * PitchMm;
            AddPin(top[i], new Point2(x, height), new Point2(x, height + StubMm), Direction.Up);
        }

        for (var i = 0; i < bottom.Count; i++)
        {
            var x = (i + 1) * PitchMm;
            AddPin(bottom[i], new Point2(x, 0), new Point2(x, -StubMm), Direction.Down);
        }

        AddText(graphics, Fit(part.Mpn, width - (2 * TextMarginMm), TitleHeightMm), TextMarginMm, height - TitleHeightMm - TextMarginMm, TitleHeightMm);

        var ordered = unique.Select(p => anchors[p]).ToList();
        var origin = ordered.Count > 0 ? ordered[0].Position : new Point2(0, 0);
        return new SymbolDef
        {
            Id = "auto",
            Graphics = ValueList.From(graphics.Select(g => Moved(g, origin))),
            PinAnchors = ValueList.From(ordered.Select(a => a with { Position = Minus(a.Position, origin) })),
        };
    }

    private static List<LocalPinRef> Side(PinDef? def, List<LocalPinRef> left, List<LocalPinRef> right, List<LocalPinRef> top, List<LocalPinRef> bottom) =>
        def switch
        {
            { Function: PinFunction.Power } => top,
            { Function: PinFunction.Ground } => bottom,
            { Direction: PinDirection.In } => left,
            { Direction: PinDirection.Out } => right,
            _ => left.Count <= right.Count ? left : right,
        };

    /// <summary>Wide enough for a name on each side and for the top and bottom pins, in whole pitches so the far stubs stay on the grid.</summary>
    private static double Width(int longestName, int columns)
    {
        var forNames = 2 * ((longestName * NameHeightMm * CharWidthRatio) + TextMarginMm);
        var wanted = Math.Max(Math.Max(MinWidthMm, Math.Min(forNames, MaxWidthMm)), (columns + 1) * PitchMm);
        return Math.Ceiling(wanted / PitchMm) * PitchMm;
    }

    private static void AddText(List<Primitive> graphics, string text, double x, double y, double heightMm)
    {
        if (text.Length > 0)
        {
            graphics.Add(new TextPrimitive(new Point2(x, y), text, heightMm));
        }
    }

    private static string Fit(string text, double widthMm, double heightMm)
    {
        var chars = (int)(widthMm / (heightMm * CharWidthRatio));
        return text.Length <= chars ? text : text[..chars];
    }

    private static Point2 Minus(Point2 point, Point2 origin) => new(point.X - origin.X, point.Y - origin.Y);

    private static Primitive Moved(Primitive primitive, Point2 origin) => primitive switch
    {
        RectanglePrimitive r => new RectanglePrimitive(Minus(r.Corner1, origin), Minus(r.Corner2, origin)),
        LinePrimitive l => new LinePrimitive(Minus(l.From, origin), Minus(l.To, origin)),
        TextPrimitive t => t with { Position = Minus(t.Position, origin) },
        _ => primitive,
    };
}
