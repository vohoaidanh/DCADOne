// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// XR-06: A recorded point in schematic navigation history: page, center, zoom, and selected entity.
/// </summary>
public sealed record NavigationLocation(SheetId SheetId, Point2 Center, double Zoom, EntityRef? SelectedEntity = null);

