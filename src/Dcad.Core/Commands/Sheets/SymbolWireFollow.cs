// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// What the Manual wire drawings of a page do when symbols they end on are moved, rotated or mirrored by a command that has no
/// scene to route with (Properties X / Y, TurnSymbols). A Manual drawing with both ends on those symbols turns as a whole, its
/// vertices with it; with one end on them its profile means nothing at the new pin, so it goes back to automatic routing.
/// An Auto drawing has no vertices and is routed again wherever it ends.
/// </summary>
internal static class SymbolWireFollow
{
    public static ValueDictionary<WireGraphicId, WireGraphic> Apply(Sheet sheet, IReadOnlySet<SymbolInstanceId> symbols, Func<Point2, Point2> transform)
    {
        var graphics = sheet.WireGraphics;
        foreach (var graphic in sheet.WireGraphics.Values.Where(g => g.Routing == WireRouting.Manual))
        {
            var (startMoves, endMoves) = (OnSymbols(graphic.Start, symbols), OnSymbols(graphic.End, symbols));
            if (!startMoves && !endMoves)
            {
                continue;
            }

            graphics = graphics.SetItem(graphic.Id, startMoves && endMoves
                ? graphic with { Vertices = ValueList.From(graphic.Vertices.Select(transform)) }
                : graphic with { Routing = WireRouting.Auto, Vertices = [] });
        }

        return graphics;
    }

    /// <summary>Every Manual drawing with an end on <paramref name="symbols"/> goes back to automatic routing: they move by different
    /// amounts, so no profile can follow.</summary>
    public static ValueDictionary<WireGraphicId, WireGraphic> ToAuto(Sheet sheet, IReadOnlySet<SymbolInstanceId> symbols)
    {
        var graphics = sheet.WireGraphics;
        foreach (var graphic in sheet.WireGraphics.Values.Where(g => g.Routing == WireRouting.Manual && (OnSymbols(g.Start, symbols) || OnSymbols(g.End, symbols))))
        {
            graphics = graphics.SetItem(graphic.Id, graphic with { Routing = WireRouting.Auto, Vertices = [] });
        }

        return graphics;
    }

    /// <summary>How many Manual drawings have an end on <paramref name="symbols"/>.</summary>
    public static int CountTouching(Sheet sheet, IReadOnlySet<SymbolInstanceId> symbols) =>
        sheet.WireGraphics.Values.Count(g => g.Routing == WireRouting.Manual && (OnSymbols(g.Start, symbols) || OnSymbols(g.End, symbols)));

    /// <summary>How many Manual drawings go back to automatic routing: those with exactly one end on <paramref name="symbols"/>.</summary>
    public static int CountGoingAuto(Sheet sheet, IReadOnlySet<SymbolInstanceId> symbols) =>
        sheet.WireGraphics.Values.Count(g => g.Routing == WireRouting.Manual && OnSymbols(g.Start, symbols) != OnSymbols(g.End, symbols));

    private static bool OnSymbols(GraphicAnchor anchor, IReadOnlySet<SymbolInstanceId> symbols) =>
        anchor is PinGraphicAnchor pin && symbols.Contains(pin.Symbol);
}
