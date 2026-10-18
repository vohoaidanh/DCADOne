// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>A node on a bus: its CAN_H / LIN pin and, for differential buses, the low pin.</summary>
public sealed record BusMember(DeviceId Device, LocalPinRef High, LocalPinRef? Low);
