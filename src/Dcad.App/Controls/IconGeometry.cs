// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Controls;

/// <summary>One icon: SVG path data and the square it is drawn in (the SVG viewBox: left, top, size).</summary>
public sealed record IconGeometry(string PathData, double MinX, double MinY, double Size);
