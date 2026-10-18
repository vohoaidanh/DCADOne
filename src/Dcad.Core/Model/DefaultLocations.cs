// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Location list of a new project (editable).</summary>
public static class DefaultLocations
{
    public static ValueDictionary<string, Location> All { get; } = ValueDictionary.FromValues(
        [
            new Location("engine_bay", "Engine bay"),
            new Location("dash", "Dashboard"),
            new Location("cabin", "Cabin"),
            new Location("roof", "Roof"),
            new Location("rear", "Rear"),
            new Location("front_L", "Front left"),
            new Location("front_R", "Front right"),
            new Location("chassis", "Chassis"),
            new Location("battery_box", "Battery box"),
        ],
        l => l.Code);
}
