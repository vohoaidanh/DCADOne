// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// Auto-generated symbol: a rectangle box with pins split evenly between the left and right edges,
/// spaced evenly top to bottom. Deterministic for a given (ordered) pin list. See M4-T4.
/// </summary>
public sealed class DefaultSymbolGenerator : ISymbolGenerator
{
    private const double PinSpacingMm = 5;
    private const double MinHeightMm = 10;
    private const double WidthMm = 20;

    public SymbolDef Generate(IReadOnlyList<LocalPinRef> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);

        var leftCount = (pins.Count + 1) / 2;
        var rightCount = pins.Count - leftCount;
        var rows = Math.Max(leftCount, rightCount);
        var height = Math.Max(MinHeightMm, (rows + 1) * PinSpacingMm);

        var anchors = new List<SymbolPinAnchor>(pins.Count);
        for (var i = 0; i < leftCount; i++)
        {
            var y = height - (i + 1) * height / (leftCount + 1);
            anchors.Add(new SymbolPinAnchor(pins[i], new Point2(0, y), Direction.Left));
        }

        for (var i = 0; i < rightCount; i++)
        {
            var y = height - (i + 1) * height / (rightCount + 1);
            anchors.Add(new SymbolPinAnchor(pins[leftCount + i], new Point2(WidthMm, y), Direction.Right));
        }

        return new SymbolDef
        {
            Id = "auto",
            Graphics = [new RectanglePrimitive(new Point2(0, 0), new Point2(WidthMm, height))],
            PinAnchors = ValueList.From(anchors),
        };
    }
}
