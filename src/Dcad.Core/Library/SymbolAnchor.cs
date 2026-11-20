// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Where a text that goes with a symbol is placed (CORE-B3); names are in <see cref="SymbolAnchorNames"/>.</summary>
public sealed record SymbolAnchor(string Name, Point2 Point, HorizontalAlign HAlign = HorizontalAlign.Left)
{
    /// <summary>A text placed here is cut to this width (a generated box's pin names, CR-19); null = any width. Not stored.</summary>
    public double? MaxWidthMm { get; init; }
}
