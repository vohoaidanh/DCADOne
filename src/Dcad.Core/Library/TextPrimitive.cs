// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>A text primitive. Coordinates in millimetres, symbol- or drawing-local.</summary>
public sealed record TextPrimitive(
    Point2 Position,
    string Text,
    double HeightMm,
    HorizontalAlign HAlign = HorizontalAlign.Left,
    VerticalAlign VAlign = VerticalAlign.Baseline,
    Rotation Rotation = Rotation.R0) : Primitive;
