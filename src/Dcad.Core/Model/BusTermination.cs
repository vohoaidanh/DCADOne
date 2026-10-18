// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>A termination resistor, inside a device or as a separate terminator (<see cref="Device"/> null).</summary>
public sealed record BusTermination(DeviceId? Device, double ResistanceOhm);
