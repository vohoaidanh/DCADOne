// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Type of sheet / folio (PG-02).</summary>
public enum SheetKind
{
    Schematic = 0,
    Overview = 1,
    Cover = 2,
    Contents = 3,
    Graphic = 4,
    Formboard = 5,

    /// <summary>SR-PAGE-13: the project's devices, drawn by dcad (derived, as Contents).</summary>
    DeviceList = 6,
}

