// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// A wire started on <see cref="Sheet"/> and broken off-sheet (docs/07-ui-ux.md section 6), not yet in the
/// document: its first drawing runs from <see cref="StartAnchor"/> through <see cref="Vertices"/> to
/// <see cref="Break"/>; it is committed only once its other pin is picked on another sheet.
/// </summary>
public sealed record PendingOffSheetWire(SheetId Sheet, PinRef StartPin, PinGraphicAnchor StartAnchor, ValueList<Point2> Vertices, OffSheetAnchor Break);
